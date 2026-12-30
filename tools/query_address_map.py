#!/usr/bin/env python3
"""Look up named symbols in the supplied one-line Cyberpunk address-map JSON."""

from __future__ import annotations

import argparse
import json
import mmap
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("address_map", type=Path)
    parser.add_argument("symbol", help="exact symbol name, or a substring with --contains")
    parser.add_argument("--contains", action="store_true", help="match symbols containing the query")
    args = parser.parse_args()

    needle = args.symbol.encode("utf-8")
    count = 0
    with args.address_map.open("rb") as stream:
        with mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as data:
            position = 0
            while True:
                position = data.find(needle, position)
                if position < 0:
                    break
                start = data.rfind(b"{", 0, position)
                end = data.find(b"}", position)
                if start < 0 or end < 0:
                    position += len(needle)
                    continue
                try:
                    record = json.loads(data[start : end + 1])
                except json.JSONDecodeError:
                    position += len(needle)
                    continue
                name = record.get("symbol")
                if isinstance(name, str) and (
                    (args.contains and args.symbol in name) or (not args.contains and name == args.symbol)
                ):
                    print(json.dumps(record, ensure_ascii=False, sort_keys=True))
                    count += 1
                position += len(needle)

    print(f"matches={count}")
    return 0 if count else 1


if __name__ == "__main__":
    raise SystemExit(main())
