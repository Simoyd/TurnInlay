"""Exercise native Git hooks and a disposable local-only push destination."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile


root = Path(__file__).resolve().parents[1]
guard = root / "scripts/privacy-guard.py"
session = "ses_" + "a1" * 13
credential = "gh" + "p_" + "AbCDefGh12345zxqorv" * 2


def run(*args, blocked=None, env=None):
    result = subprocess.run(args, cwd=repo, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, env=env)
    assert credential.encode() not in result.stdout and session.encode() not in result.stdout
    if blocked:
        assert result.returncode and b"[privacy-guard] blocked:" in result.stdout and blocked in result.stdout, blocked
    else:
        assert not result.returncode, args[0:2]
    return result.stdout.strip()


def git(*args, **kwargs):
    return run("git", *args, **kwargs)


def install(**kwargs):
    run(sys.executable, "-I", guard, "install", **kwargs)


(root / "artifacts").mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=root / "artifacts") as tmp:
    repo = Path(tmp)
    remote = repo / "destination.git"
    git("init", "-q", "--bare", remote)
    git("init", "-q", "-b", "main")
    git("config", "user.name", "Guard fixture")
    git("config", "user.email", "fixture@example.invalid")
    (repo / ".gitignore").write_bytes((root / ".gitignore").read_bytes())
    path = repo / "part\none"
    path.write_text("safe\n")
    git("add", ".gitignore", path)
    git("commit", "-qm", "base")
    base = git("rev-parse", "HEAD")

    # Seed untrusted incoming history before activating any hook. A clean tip
    # must not hide an intermediate credential or a merge-only resolution.
    git("switch", "-qc", "incoming")
    path.write_text("github_token = " + credential + "\n")
    git("commit", "-qam", "intermediate")
    path.write_text("safe\n")
    git("commit", "-qam", "clean again")
    git("switch", "-qc", "side", "main")
    (repo / "side").write_text("side")
    git("add", "side")
    git("commit", "-qm", "side")
    git("switch", "-qc", "merged", "main")
    git("merge", "--no-ff", "--no-commit", "side")
    path.write_text(session)
    git("commit", "-qam", "resolution")
    git("switch", "-qc", "pairing", "main")
    token = repo / "bearer-token"
    token.write_text("0a" * 32)
    git("add", "-f", token)
    git("commit", "-qm", "pairing fixture")
    git("switch", "-q", "main")

    existing = repo / ".git/hooks/post-commit"
    existing.write_text("#!/bin/sh\nexit 0\n")
    existing.chmod(0o700)
    install(blocked=b"existing hooks")
    assert existing.read_text() == "#!/bin/sh\nexit 0\n"
    existing.unlink()
    # A move preserves the Git admin ID. A missing include target must not
    # leave a stale entry for that ID or release one belonging to a sibling.
    linked = repo / "OpenCodeAvalonia-first"
    moved = repo / "OpenCodeAvalonia-second"
    git("worktree", "add", "-q", "-b", "ai/first", linked, "main")
    run("bash", "-c", 'cd "$1" && python3 -I "$2" install', "_", linked, guard)
    git("worktree", "move", linked, moved)
    admin = Path(os.fsdecode(git("-C", moved, "rev-parse", "--absolute-git-dir")))
    (admin / "oca-privacy/config").unlink()
    run("bash", "-ec", '''
        source "$1"
        scope="$(oca_task_hook_scope "$2")"
        test "$scope" = "$3"
        git worktree remove "$2"
        oca_release_task_hooks "$PWD" "$scope"
    ''', "_", root / "scripts/agent-workflow-local.sh", moved, admin)
    assert b"includeif" not in git("config", "--local", "--name-only", "--list").lower()
    install()
    install()
    git("push", "-q", remote, "main")
    git("push", "-q", remote, "main:good", "incoming:bad", blocked=b"possible credential")
    git("push", "-q", remote, "merged:main", blocked=b"execution identifier")
    git("push", "-q", remote, "pairing:main", blocked=b"private file name")
    assert git("--git-dir", remote, "for-each-ref", "--format=%(refname)") == b"refs/heads/main"
    run(sys.executable, "-I", guard, "history", git("rev-parse", "incoming"), base, blocked=b"possible credential")
    run(sys.executable, "-I", guard, "history", "0" * 40, blocked=b"failure")

    # Verify actual index contents, not the filesystem. Disable neither the
    # hook nor the scanner; an inline allow marker must not suppress a finding.
    for text, reason in [
        ("github_token = " + credential + " # gitleaks:allow", b"possible credential"),
        (session, b"execution identifier"),
        ("1" * 12 + "4abc" + "8" * 16, b"execution identifier"),
        ("/home/" + "someone/docs", b"profile path"),
        ("/home/" + "someone", b"profile path"),
        ("C:" + "\\Users\\" + "someone\\docs", b"profile path"),
        ("C:" + "\\Users\\" + "Tést Person\\docs", b"profile path"),
        ("/home/" + "useré/docs", b"profile path"),
        ("http://" + "192.168.1.20/mcp", b"private network"),
        ("http://" + "[fd00::1]/mcp", b"private network"),
        ("https://" + "guest@[fd00::1]/mcp", b"private network"),
        ("capture\0bytes", b"binary"),
    ]:
        path.write_text(text)
        git("add", path)
        path.write_text("safe\n")
        git("commit", "-qm", "check staged", blocked=reason)
        assert git("rev-parse", "HEAD") == base
    path.write_text("safe revision\n")
    git("add", path)
    path.write_text(session)
    git("commit", "-qm", session, blocked=b"execution identifier")
    git("commit", "-qm", "index only")
    assert git("show", "HEAD:" + path.name) == b"safe revision"
    path.write_text("safe revision\n")
    git("push", "-q", remote, "main")

    for name in (".env.local", "private.key", "credentials.json", "auth.json", "opencode.jsonc",
                 "bearer-token", "windows-dump-token", "opencode-merge-fragment.json"):
        assert git("check-ignore", "--", name) == name.encode()
        (repo / name).write_text("0a" * 32)
        git("add", "-f", name)
        git("commit", "-qm", "force-added", blocked=b"private file name")
        git("rm", "-q", "--cached", name)
        (repo / name).unlink()
    git("mv", "-f", path, "credentials.json")
    git("commit", "-qm", "rename", blocked=b"private file name")
    broken = repo / "gitleaks"
    for command in ("exit 3", "echo false", "echo '{}'", "echo 0"):
        broken.write_text("#!/bin/sh\n" + command + "\n")
        broken.chmod(0o700)
        run(sys.executable, "-I", guard, "history", base, blocked=b"Gitleaks",
            env=dict(os.environ, PATH=str(repo) + os.pathsep + os.environ["PATH"]))

print("Privacy guard: index, messages, history, merge, local pushes and failure handling passed.")
