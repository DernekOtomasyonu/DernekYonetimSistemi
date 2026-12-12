"""Build the versioned PostgreSQL COPY packages from a completed Yapı.Net MAKS snapshot."""
import argparse
import gzip
import hashlib
import json
from pathlib import Path
import sqlite3
import struct
import uuid
import zlib

parser = argparse.ArgumentParser()
parser.add_argument("snapshot", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
if Path(str(args.snapshot) + "-wal").exists() and Path(str(args.snapshot) + "-wal").stat().st_size:
    raise ValueError("Use a checkpointed snapshot with no pending WAL.")
db = sqlite3.connect(args.snapshot.resolve().as_uri() + "?immutable=1", uri=True)
args.output.mkdir(exist_ok=True, parents=True)
parts = []
counts = [0] * 5
missing = []
rows = 0
part = None
raw = None

def close_part():
    part.write(struct.pack("!h", -1))
    part.close()
    raw.close()
    parts.append({"file": path.name, "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})

for depth, parent, status, payload, expected in db.execute("SELECT level,parent,status,payload,feature_count FROM requests ORDER BY rowid"):
    if status != 1:
        missing.append({"depth": depth, "parent": parent})
        continue
    features = json.loads(gzip.decompress(payload))["features"]
    if len(features) != expected:
        raise ValueError(f"Source count mismatch at {depth}/{parent}")
    children = {}
    for feature in features:
        prop = feature["properties"]
        key = prop["id"].strip("{}").lower()
        name = prop["text"].strip()
        if not name:
            raise ValueError(f"Conflicting or empty label at {depth}/{parent}/{key}")
        children[key] = min(name, children.get(key, name))
    if not children:
        continue
    if part is None or raw.tell() >= 24 * 1024 * 1024:
        if part is not None:
            close_part()
        path = args.output / f"tr-maks-{len(parts):03d}.copy.gz"
        raw = path.open("wb")
        part = gzip.GzipFile(fileobj=raw, mode="wb", mtime=0, compresslevel=1)
        part.write(b"PGCOPY\n\xff\r\n\x00" + bytes(8))
    parent_bytes = bytes(16) if parent == "root" else uuid.UUID(parent).bytes
    body = zlib.compress(json.dumps(children, ensure_ascii=False, separators=(",", ":")).encode(), 1)
    part.write(struct.pack("!hi", 4, 2) + b"TR" + struct.pack("!iii", 4, depth, 16) + parent_bytes + struct.pack("!i", len(body)) + body)
    counts[depth - 1] += len(children)
    rows += 1
if part is not None:
    close_part()
manifest = {"source": "TKGM MAKS / Yapı.Net", "rows": rows, "linksByDepth": counts, "unavailableParents": missing, "parts": parts}
(args.output / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
print(rows, counts, flush=True)
