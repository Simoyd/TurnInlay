#!/usr/bin/env python3
"""Isolated generated-owner and SQLite/WAL safety fixtures; no real artifacts."""

import importlib.util
import shutil
import sqlite3
import subprocess
import sys
from pathlib import Path

repo, temporary = map(Path, sys.argv[1:])
# Import the production guard without writing cache files beside source.
sys.dont_write_bytecode = True
spec = importlib.util.spec_from_file_location("wrangler_guard", repo / "scripts/agent-cleanup-wrangler.py")
guard = importlib.util.module_from_spec(spec)
spec.loader.exec_module(guard)
root = temporary / "upstream-fixture"
root.mkdir()
subprocess.run(["git", "init", "--quiet", str(root)], check=True)
(root / ".git/info/exclude").write_text("artifacts/\n.astro/\n.wrangler/\n/public/\nservices/www/public/\n")
library = repo / "scripts/agent-workflow-local.sh"


def bash(script, *args, passed=True, expected=""):
    result = subprocess.run(["bash", "-c", 'set -euo pipefail; source "$1"; ' + script,
                             "_", str(library), str(root), *map(str, args)], capture_output=True, text=True)
    assert (result.returncode == 0) == passed, result.stderr
    assert expected in result.stderr, result.stderr
    return result.stdout


def safe(relative, passed=True, expected=""):
    return bash('oca_assert_known_cleanup_artifact_safe "$2" "$3" "upstream/opencode/$3" "!!"',
                relative, passed=passed, expected=expected)


def database(path, schema):
    with sqlite3.connect(path) as db:
        db.executescript(schema)


web = ["services/www/public/cli.json", "services/www/public/openapi.json", "services/www/.wrangler/deploy/config.json"]
for package, collection in [("packages/posts", "posts"), ("services/www", "docs")]:
    web.extend(f"{package}/.astro/{leaf}" for leaf in [
        "content-assets.mjs", "content-modules.mjs", "content.d.ts", "types.d.ts",
        "integrations/_astrojs_cloudflare/cloudflare.d.ts", f"collections/{collection}.schema.json",
    ])
for name in web + ["artifacts/typecheck/cache.log"]:
    path = root / name
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("generated")
    safe(name if name in web else "artifacts")
    bash('! oca_is_known_disposable_artifact "upstream/opencode/$3" "??"', name)

unknowns = [
    "packages/posts/.astro/session/bin/data", "services/www/.astro/session/node_modules/data",
    "packages/posts/.astro/collections/docs.schema.json", "services/www/.astro/collections/posts.schema.json",
    "services/www/.astro/session/.astro/content-assets.mjs", "services/www/.wrangler/unknown/dist/data",
    "services/www/.wrangler/state/v3/d1/database.sqlite", "packages/other/artifacts/cache.log",
    ".opencode/bin/authored", ".husky/_/node_modules/authored",
]
for name in unknowns:
    bash('! oca_is_known_disposable_artifact "upstream/opencode/$3" "!!"', name)

# File owners cannot silently become directories, links, tracked files, or use
# symlinked ancestors. Every negative preserves the fixture's content.
leaf = root / web[0]
leaf.unlink()
leaf.mkdir()
safe(web[0], passed=False, expected="not a regular file")
leaf.rmdir()
leaf.symlink_to(root / web[1])
safe(web[0], passed=False, expected="Symbolic-link cleanup owner")
leaf.unlink()
leaf.write_text("generated")
subprocess.run(["git", "-C", str(root), "add", "-f", web[0]], check=True)
safe(web[0], passed=False, expected="Tracked files block cleanup")
subprocess.run(["git", "-C", str(root), "rm", "--cached", "--quiet", web[0]], check=True)
public = leaf.parent
public.rename(public.with_name("public-saved"))
public.symlink_to(public.with_name("public-saved"), target_is_directory=True)
safe(web[0], passed=False, expected="Symbolic-link traversal")
public.unlink()
public.with_name("public-saved").rename(public)
(root / "artifacts/.git").mkdir()
safe("artifacts", passed=False, expected="Nested Git metadata")
(root / "artifacts/.git").rmdir()

owners = ["services/www/.wrangler/state/v3/" + suffix for suffix in [
    "cache/miniflare-CacheObject", "kv/miniflare-KVNamespaceObject", "observability/miniflare-wobs-trace-store",
]]
for owner in owners:
    path = root / owner
    path.mkdir(parents=True)
    database(path / "metadata.sqlite", guard.METADATA_SCHEMA)
    safe(owner)
    bash('! oca_is_known_disposable_artifact "upstream/opencode/$3" "??"', owner)

observability = root / owners[2]
trace = observability / guard.TRACE_DB
database(trace, guard.TRACE_SCHEMA)
with sqlite3.connect(trace) as db:
    db.execute("INSERT INTO logs(trace_id,seq,message) VALUES('fixture',1,'disposable diagnostic')")
    db.execute("INSERT INTO spans(trace_id,span_id) VALUES('fixture','span')")
safe(owners[2])

kv = root / owners[1]
metadata = kv / "metadata.sqlite"
kv.rename(kv.with_name(kv.name + "-saved"))
kv.symlink_to(kv.with_name(kv.name + "-saved"), target_is_directory=True)
safe(owners[1], passed=False, expected="Symbolic-link cleanup owner")
kv.unlink()
kv.with_name(kv.name + "-saved").rename(kv)
(kv / ".git").mkdir()
safe(owners[1], passed=False, expected="Nested Git metadata")
(kv / ".git").rmdir()
subprocess.run(["git", "-C", str(root), "add", "-f", str(metadata.relative_to(root))], check=True)
safe(owners[1], passed=False, expected="Tracked files block cleanup")
subprocess.run(["git", "-C", str(root), "rm", "--cached", "--quiet", str(metadata.relative_to(root))], check=True)
wrangler = root / "services/www/.wrangler"
wrangler.rename(wrangler.with_name("wrangler-saved"))
wrangler.symlink_to(wrangler.with_name("wrangler-saved"), target_is_directory=True)
safe(owners[1], passed=False, expected="Symbolic-link traversal")
wrangler.unlink()
wrangler.with_name("wrangler-saved").rename(wrangler)
with sqlite3.connect(metadata) as db:
    db.execute("INSERT INTO _cf_ALARM VALUES('fixture',1,'fixture')")
safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
# Validate the whole collection before any deletion, including earlier owners.
bash('oca_reset_cleanup_artifact_state; oca_collect_cleanup_artifacts "$2" upstream upstream/opencode/ no; '
     'oca_remove_known_cleanup_artifacts', passed=False, expected="SQLite cleanup guard failed")
assert all((root / name).exists() for name in web)
with sqlite3.connect(metadata) as db:
    db.execute("DELETE FROM _cf_ALARM")

for name in ["unknown.sqlite", "blobs", "bin", "metadata.sqlite-journal"]:
    extra = kv / name
    extra.write_text("retain")
    safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
    extra.unlink()
with sqlite3.connect(metadata) as db:
    db.execute("CREATE TABLE unexpected(value)")
safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
metadata.unlink()
metadata.write_bytes(b"malformed")
safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
metadata.unlink()
metadata.symlink_to(root / owners[0] / "metadata.sqlite")
safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
metadata.unlink()
database(metadata, guard.METADATA_SCHEMA)
metadata.chmod(0)
safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
metadata.chmod(0o600)
with sqlite3.connect(trace) as db:
    db.execute("CREATE TABLE application_state(value)")
safe(owners[2], passed=False, expected="SQLite cleanup guard failed")
with sqlite3.connect(trace) as db:
    db.execute("DROP TABLE application_state")

# WAL-only row and schema changes must be visible; immutable=1 would miss these.
# Keep the writer alive synchronously while the child inspects the committed WAL.
with sqlite3.connect(metadata) as writer:
    writer.execute("PRAGMA journal_mode=WAL")
    writer.execute("PRAGMA wal_autocheckpoint=0")
    writer.execute("INSERT INTO _cf_ALARM VALUES('wal-only',1,'fixture')")
    writer.commit()
    assert Path(str(metadata) + "-wal").stat().st_size > 32
    safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
    writer.execute("DELETE FROM _cf_ALARM")
    writer.commit()
    safe(owners[1])
    writer.execute("CREATE TABLE wal_only(value)")
    writer.commit()
    safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
    writer.execute("DROP TABLE wal_only")
    writer.commit()
    safe(owners[1])
    # Copy the fixture's committed WAL to retain it after closing the writer.
    saved_wal = Path(str(metadata) + "-wal").read_bytes()
    saved_db = metadata.read_bytes()
writer.close()
metadata.write_bytes(saved_db)
wal = Path(str(metadata) + "-wal")
wal.write_bytes(saved_wal[:-1])
safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
wal.write_bytes(saved_wal[:-1] + bytes([saved_wal[-1] ^ 1]))
safe(owners[1], passed=False, expected="SQLite cleanup guard failed")
wal.unlink()
metadata.unlink()
database(metadata, guard.METADATA_SCHEMA)

# Diagnostic data in a valid trace WAL remains deliberately disposable.
with sqlite3.connect(trace) as writer:
    writer.execute("PRAGMA journal_mode=WAL")
    writer.execute("INSERT INTO logs(trace_id,seq) VALUES('wal-only',1)")
    writer.commit()
    safe(owners[2])
writer.close()

# Missing inspection tooling fails closed; Bash's other guard tools stay native.
bin_dir = temporary / "guard-path"
bin_dir.mkdir()
for command in ("git", "find"):
    (bin_dir / command).symlink_to(shutil.which(command))
bash('PATH="$4"; oca_assert_known_cleanup_artifact_safe "$2" "$3" "upstream/opencode/$3" "!!"',
     owners[0], bin_dir, passed=False, expected="Python3 SQLite inspection is required")

bash('oca_reset_cleanup_artifact_state; oca_collect_cleanup_artifacts "$2" upstream upstream/opencode/ no; '
     '[ "${#OCA_UNKNOWN_ARTIFACT_PATHS[@]}" -eq 0 ]; oca_remove_known_cleanup_artifacts')
assert all(not (root / name).exists() for name in web + owners + ["artifacts"])
print("Generated web/SQLite safety and whole-collection deletion fixtures passed.")
