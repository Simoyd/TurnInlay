#!/usr/bin/env python3
"""Fail-closed inspection of three exact task-local generated Wrangler owners.

Called only after the Bash owner/ancestor/ignore/tracked/nested-Git guards.
No deletion, payload output, external profile discovery, or generic DB API.
"""

import re
import sqlite3
import stat
import struct
import sys
from contextlib import closing
from pathlib import Path


TRACE_DB = "a590acd76969f996ec6e4b599c3c09f58c283a76f2d61392b5d3046caf557602.sqlite"
METADATA_SCHEMA = """
CREATE TABLE _cf_ALARM (
  actor_id TEXT PRIMARY KEY,
  scheduled_time INTEGER,
  actor_name TEXT
) WITHOUT ROWID;
"""
TRACE_SCHEMA = """
CREATE TABLE spans (
  trace_id TEXT NOT NULL,
  span_id TEXT NOT NULL,
  parent_id TEXT,
  service TEXT,
  name TEXT,
  kind TEXT,
  start_ms INTEGER,
  duration_ms INTEGER,
  outcome TEXT,
  error TEXT,
  attributes BLOB,
  created_at TEXT DEFAULT (datetime('now')),
  PRIMARY KEY (trace_id, span_id)
);
CREATE INDEX spans_roots ON spans (start_ms) WHERE parent_id IS NULL;
CREATE TABLE logs (
  trace_id TEXT NOT NULL,
  span_id TEXT,
  seq INTEGER NOT NULL,
  ts_ms INTEGER,
  level TEXT,
  message TEXT,
  operation TEXT,
  created_at TEXT DEFAULT (datetime('now')),
  PRIMARY KEY (trace_id, seq)
);
CREATE INDEX logs_by_level ON logs (level);
"""


def require(condition):
    if not condition:
        raise ValueError("conditional generated state not proven")


def schema(db):
    # Only schema is read, never diagnostic payloads. Ignore formatting and the
    # producer's SQL comments, but preserve all schema objects and constraints.
    return [
        (kind, name, table, " ".join(re.sub(r"--[^\n]*", "", sql).split()) if sql else None)
        for kind, name, table, sql in db.execute(
            "SELECT type,name,tbl_name,sql FROM sqlite_schema ORDER BY type,name"
        )
    ]


def check_wal(path):
    # SQLite can silently ignore a corrupt/truncated WAL. Do not let that hide
    # metadata rows: verify the complete WAL framing/checksum before backup.
    if not path.exists():
        return
    with path.open("rb") as stream:
        header = stream.read(32)
        if not header:
            return
        require(len(header) == 32)
        magic, version, page_size, _, salt1, salt2, sum1, sum2 = struct.unpack(">8I", header)
        require(magic in (0x377F0682, 0x377F0683) and version == 3007000)
        require(512 <= page_size <= 65536 and page_size & (page_size - 1) == 0)
        endian = "<" if magic == 0x377F0682 else ">"

        def checksum(data, first=0, second=0):
            values = struct.unpack(f"{endian}{len(data) // 4}I", data)
            for i in range(0, len(values), 2):
                first = (first + values[i] + second) & 0xFFFFFFFF
                second = (second + values[i + 1] + first) & 0xFFFFFFFF
            return first, second

        require(checksum(header[:24]) == (sum1, sum2))
        commit = None
        while frame := stream.read(24 + page_size):
            require(len(frame) == 24 + page_size)
            page, commit, frame_salt1, frame_salt2, expected1, expected2 = struct.unpack(">6I", frame[:24])
            require(page != 0 and (frame_salt1, frame_salt2) == (salt1, salt2))
            sum1, sum2 = checksum(frame[:8] + frame[24:], sum1, sum2)
            require((sum1, sum2) == (expected1, expected2))
        require(commit is None or commit != 0)


def check_db(path, expected_sql, empty_metadata):
    check_wal(path.with_name(path.name + "-wal"))
    with closing(sqlite3.connect(path.as_uri() + "?mode=ro", uri=True)) as source:
        with closing(sqlite3.connect(":memory:")) as snapshot, closing(sqlite3.connect(":memory:")) as expected:
            # mode=ro, not immutable=1: include committed WAL-only rows/schema.
            source.backup(snapshot)
            require(snapshot.execute("PRAGMA quick_check").fetchall() == [("ok",)])
            expected.executescript(expected_sql)
            require(schema(snapshot) == schema(expected))
            if empty_metadata:
                require(snapshot.execute('SELECT count(*) FROM "_cf_ALARM"').fetchone() == (0,))


def inspect(owner):
    require(owner.is_absolute() and owner.is_dir() and not owner.is_symlink())
    allowed_owners = (
        "services/www/.wrangler/state/v3/cache/miniflare-CacheObject",
        "services/www/.wrangler/state/v3/kv/miniflare-KVNamespaceObject",
        "services/www/.wrangler/state/v3/observability/miniflare-wobs-trace-store",
    )
    require(any(owner.as_posix().endswith("/" + suffix) for suffix in allowed_owners))
    names = {"metadata.sqlite"}
    if owner.name == "miniflare-wobs-trace-store":
        names.add(TRACE_DB)
    entries = {entry.name: entry for entry in owner.iterdir()}
    allowed = {name + suffix for name in names for suffix in ("", "-wal", "-shm")}
    require(set(entries) <= allowed and "metadata.sqlite" in entries)
    for entry in entries.values():
        require(stat.S_ISREG(entry.lstat().st_mode))
    for name in names:
        if name not in entries:
            require(name + "-wal" not in entries and name + "-shm" not in entries)
            continue
        check_db(entries[name], METADATA_SCHEMA if name == "metadata.sqlite" else TRACE_SCHEMA,
                 empty_metadata=name == "metadata.sqlite")


if __name__ == "__main__":
    try:
        require(len(sys.argv) == 2)
        inspect(Path(sys.argv[1]))
    except (OSError, ValueError, sqlite3.Error, struct.error):
        # Never echo database paths, schema text, or exception payloads.
        print("[agent-workflow:blocked] Wrangler generated SQLite state was not proven disposable.", file=sys.stderr)
        sys.exit(1)
