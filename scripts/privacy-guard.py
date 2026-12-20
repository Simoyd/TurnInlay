#!/usr/bin/env -S python3 -I
"""Offline parent-repository Git guard. Never print file contents or scanner output."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys


def stop(reason):
    sys.exit("[privacy-guard] blocked: " + reason)


def git(*args, data=b""):
    return subprocess.run(
        ["git", "-c", "submodule.recurse=false", *args], input=data,
        stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, check=True,
    ).stdout


def install():
    # A scoped include works without enabling extensions.worktreeConfig for other
    # checkouts. Copy the reviewed guard into Git metadata, not a checkout hook
    # directory whose contents change when switching to another branch.
    common = Path(os.fsdecode(git("rev-parse", "--path-format=absolute", "--git-common-dir").rstrip(b"\n")))
    admin = Path(os.fsdecode(git("rev-parse", "--absolute-git-dir").rstrip(b"\n")))
    if admin == common:
        condition = str(admin)
        config = "turninlay-privacy/config"
        if any(ch in condition for ch in "*?[]\\\n"):
            stop("unsupported Git directory for a literal hook scope")
    else:
        if admin.parent != common / "worktrees" or not re.fullmatch(r"TurnInlay-[a-z0-9-]+", admin.name):
            stop("expected an assigned task worktree")
        condition = "./worktrees/" + admin.name
        config = f"worktrees/{admin.name}/turninlay-privacy/config"
    key = f"includeIf.gitdir:{condition}.path"
    dest = admin / "turninlay-privacy"
    hooks = ("pre-commit", "pre-merge-commit", "commit-msg", "pre-push")
    source = Path(__file__).read_bytes()
    current = Path(os.fsdecode(git("rev-parse", "--path-format=absolute", "--git-path", "hooks").rstrip(b"\n")))
    if current == dest:
        if all((dest / h).read_bytes() == source and os.access(dest / h, os.X_OK) for h in hooks):
            return
        stop("installed hooks differ; review before replacing them")
    if b"core.hookspath" in git("config", "--name-only", "--list").lower().splitlines() or (
        current.exists() and any(not f.name.endswith(".sample") and os.access(f, os.X_OK) for f in current.iterdir())
    ):
        stop("existing hooks or hooksPath; preserve them and review integration manually")
    if key.encode().lower() in git("config", "--local", "--name-only", "--list").lower().splitlines():
        stop("existing worktree hook include")
    dest.mkdir(mode=0o700)
    for hook in hooks:
        with (dest / hook).open("xb") as f:
            f.write(source)
            os.fchmod(f.fileno(), 0o700)
    git("config", "--file", str(dest / "config"), "core.hooksPath", str(dest))
    git("config", "--local", "--add", key, config)
    try:
        if git("rev-parse", "--path-format=absolute", "--git-path", "hooks") != os.fsencode(dest) + b"\n":
            stop("Git did not select the scoped hooks")
    except (subprocess.CalledProcessError, OSError, SystemExit):
        git("config", "--local", "--fixed-value", "--unset-all", key, config)
        raise


def privacy(data, label):
    if (re.search(rb"ses_[a-f0-9]{12}[A-Za-z0-9]{14}", data)
            or re.search(rb"(?i)(?<![a-f0-9])[a-f0-9]{12}4[a-f0-9]{3}[89ab][a-f0-9]{15}(?![a-f0-9])", data)):
        stop(f"execution identifier in {label}")
    for match in re.finditer(
        rb"(?i)(?<![\w.])(?:/home/|/Users/|/mnt/[a-z]/Users/|[a-z]:[\\/]+Users[\\/]+)"
        rb"(?!(?:operator|user|dev|me|alice|test|linuxbrew|private-user|"
        rb"repo|example|sample|\.\.\.|user space|name with private-spaced-path)(?:[^\w. \x80-\xff-]|$))"
        rb"[\w.\x80-\xff-]+", data,
    ):
        # Two exact, reviewed synthetic WSL test lines in archived revisions.
        # Do not exempt the username, a whole file or other matches in the blob.
        start = data.rfind(b"\n", 0, match.start()) + 1
        end = data.find(b"\n", match.end())
        line = data[start:] if end < 0 else data[start:end]
        if not label.startswith("blob ") or hashlib.sha256(line).hexdigest() not in {
            "ca949ef5052aef61a099ca090316f93796c100d8ae7da6c71260983f32041412",
            "fe78faea8af03a7ad4f8f2300bb47a2d1f0cfed5227afcd5c26aa3121f5d2297",
        }:
            stop(f"personal profile path in {label}")
    if re.search(rb"(?i)https?://(?:[^\s/@?#]+@)?(?:10\.|192\.168\.|172\.(?:1[6-9]|2\d|3[01])\.|\[(?:f[cd]|fe[89ab]))", data):
        stop(f"private network endpoint in {label}")


def scan(records):
    # Group whole objects to amortize process startup. Never split/truncate a file.
    batch = bytearray()
    lines = []

    def check():
        result = subprocess.run(
            [scanner, "stdin", "--no-banner", "--no-color", "--redact=100",
             "--ignore-gitleaks-allow", "--gitleaks-ignore-path=/dev/null",
             "--report-format=json", "--report-path=-", "--exit-code=42"],
            input=batch, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
            env={"PATH": os.environ["PATH"], "GITLEAKS_CONFIG_TOML": "[extend]\nuseDefault = true\n"},
        )
        if result.returncode == 42:
            first = json.loads(result.stdout)[0]["StartLine"]
            label = next((label for end, label in lines if first <= end), "input")
            stop(f"possible credential in {label}; inspect privately")
        if result.returncode != 0 or json.loads(result.stdout) != []:
            stop("Gitleaks could not complete a clean scan")
        batch.clear()
        lines.clear()

    for label, data in records:
        privacy(data, label)
        if b"\0" in data:
            stop(f"binary or unsupported text in {label}; keep captures and binaries outside Git")
        batch.extend(data)
        batch.extend(b"\n\n")
        lines.append(((lines[-1][0] if lines else 0) + data.count(b"\n") + 2, label))
        if len(batch) >= 16 * 1024 * 1024:
            check()
    if batch:
        check()


def objects(commits, changes):
    fields = changes.split(b"\0")
    if fields.pop() or len(fields) % 2:
        stop("incomplete Git diff")
    blobs = set()
    for i in range(0, len(fields), 2):
        _, mode, _, oid, status = fields[i].split()
        path = fields[i + 1]
        if status not in (b"A", b"M", b"T") or not path:
            stop("unexpected Git diff record")
        if re.search(
            rb"(?i)(?:^|/)(?:\.env|credentials|secrets?|id_rsa|id_ecdsa|id_ed25519)(?:[./]|$)"
            rb"|(?:^|/)(?:\.netrc|\.npmrc|\.pypirc|\.git-credentials|auth\.json|\.dump-mcp-local)(?:/|$)"
            rb"|(?:^|/)(?:bearer-token|windows-dump-token|opencode-merge-fragment\.json|native-api\.json|opencode-v2\.db(?:-.*)?|shell-state\.json)$"
            rb"|(?:^|/)sidecar-state/"
            rb"|\.(?:pem|key|p12|pfx|jks|dmp|binlog)$|^(?:opencode\.jsonc|\.opencode/opencode\.jsonc?)$",
            path,
        ):
            stop("credential or private file name; review the Git path list")
        yield "file name", path
        if mode != b"160000":  # The fork has its own history and hook policy.
            blobs.add(oid)

    # These three immutable versions of two July plans trip generic-api-key on
    # ordinary prose. No path-wide exclusion: any edit creates a new blob.
    reviewed = {
        b"64924f5c60d11f3420fb1b1aeaf82dd0392ff440",
        b"4236f2748d17cd435c44a31c126043d49ffb00fe",
        b"2740f1d3a30106f0ea4d0caf2988eda6ecf4b3b5",
    }
    with subprocess.Popen(["git", "cat-file", "--batch"], stdin=subprocess.PIPE,
                          stdout=subprocess.PIPE, stderr=subprocess.DEVNULL) as cat:
        for kind, ids in ((b"commit", commits), (b"blob", blobs)):
            for oid in ids:
                cat.stdin.write(oid + b"\n")
                cat.stdin.flush()
                actual, typ, size = cat.stdout.readline().split()
                if (actual, typ) != (oid, kind):
                    stop("unexpected Git object")
                data = cat.stdout.read(int(size))
                if len(data) != int(size) or cat.stdout.read(1) != b"\n":
                    stop("incomplete Git object")
                if oid not in reviewed:
                    yield kind.decode() + " " + oid[:12].decode(), data
        cat.stdin.close()
        if cat.wait():
            stop("Git object read failed")


def history(tip, base=None):
    for oid in (tip, base):
        if oid is not None and (not re.fullmatch(rb"[0-9a-f]{40}", oid) or git("cat-file", "-t", oid) != b"commit\n"):
            stop("expected available full commit IDs, not tag, tree or blob objects")
    commits = git("rev-list", tip, *([b"^" + base] if base else []))
    # -m includes merge resolutions, --no-renames also checks the destination
    # name when the underlying blob was already present in the base.
    changes = git("diff-tree", "--stdin", "--root", "-m", "-r", "--no-commit-id", *diff, data=commits)
    scan(objects(commits.splitlines(), changes))


if __name__ == "__main__":
    os.environ.update(GIT_NO_REPLACE_OBJECTS="1", GIT_NO_LAZY_FETCH="1")
    scanner = shutil.which("gitleaks") or str(Path.home() / ".local/bin/gitleaks")
    if not os.access(scanner, os.X_OK):
        stop("Gitleaks required on PATH or in ~/.local/bin")
    diff = ("--raw", "-z", "--no-abbrev", "--no-renames", "--diff-filter=AMT",
            "--no-ext-diff", "--no-textconv", "--ignore-submodules=none")
    mode = Path(__file__).name
    args = sys.argv[1:]
    if mode == "privacy-guard.py" and args:
        mode, *args = args
    try:
        grafts = Path(os.fsdecode(git("rev-parse", "--git-path", "info/grafts").rstrip(b"\n")))
        if (git("rev-parse", "--is-shallow-repository") != b"false\n" or grafts.exists()
                or "GIT_GRAFT_FILE" in os.environ or b".promisor\n" in git("config", "--name-only", "--list").lower()):
            stop("full, ungrafted local history required")
        if mode == "install" and not args:
            install()
        elif mode in ("pre-commit", "pre-merge-commit"):
            if git("ls-files", "--unmerged", "-z"):
                stop("unmerged index")
            scan(objects([], git("diff", "--cached", *diff)))
        elif mode == "commit-msg" and len(args) == 1:
            scan([("commit message", Path(args[0]).read_bytes())])
        elif mode == "pre-push":
            for line in sys.stdin.buffer:
                _, tip, dest, old = line.split()
                if tip == b"0" * 40:
                    continue
                if not dest.startswith(b"refs/heads/"):
                    stop("only branch updates are supported")
                scan([("destination ref", dest)])
                history(tip, None if old == b"0" * 40 else old)
        elif mode == "history" and len(args) in (1, 2):
            history(*map(os.fsencode, args))
        else:
            stop("usage: privacy-guard.py install | pre-commit | history TIP [BASE]")
    except (OSError, subprocess.CalledProcessError, ValueError, KeyError, IndexError, TypeError):
        stop("Git or scanner failure; check the local toolchain and repository")
