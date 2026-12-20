"""Inspect the trusted release artifact. Only the Python 3.11+ standard library is needed."""
import argparse
from hashlib import file_digest
from pathlib import Path
import struct
from reader import GG

def main():
    p = argparse.ArgumentParser()
    p.add_argument("file", type=Path)
    path = p.parse_args().file
    with path.open("rb") as f:
        checksum = file_digest(f, "sha256").hexdigest()
    if checksum != "c237e40eae555e6522dadb23eb07edc32e61aa281a648c778f1d63815a1667fa":
        raise SystemExit("This file does not match the v1.0.0 Japanese draft.")
    gg = GG(path)
    dims, kind, offset = gg.tables["d2t"]
    if (dims, kind) != ((40960,), 26):
        raise SystemExit("Expected I32[40960].")
    with path.open('rb') as f:
        f.seek(gg.start + offset)
        ids = struct.unpack("<40960i", f.read(4 * 40960))
    print("sha256", checksum)
    print("tensors", gg.nt, "selector_hidden", gg.tables["selector_hidden.weight"][0])
    print("rows", len(ids), "unique", len(set(ids)), "min", min(ids), "max", max(ids))
    print("beyond first 131072", sum(t >= 131072 for t in ids))

if __name__ == "__main__":
    main()
