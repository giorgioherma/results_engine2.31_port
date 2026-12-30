#!/usr/bin/env python3
"""Read minidump metadata and map exact string hits back to target virtual addresses."""

from __future__ import annotations

import argparse
import mmap
import struct
from pathlib import Path


STREAM_NAMES = {
    3: "ThreadListStream",
    4: "ModuleListStream",
    5: "MemoryListStream",
    6: "ExceptionStream",
    7: "SystemInfoStream",
    8: "ThreadExListStream",
    9: "Memory64ListStream",
    12: "HandleDataStream",
    14: "UnloadedModuleListStream",
    15: "MiscInfoStream",
    16: "MemoryInfoListStream",
    17: "ThreadInfoListStream",
    22: "HandleOperationListStream",
}


def read_layout(stream) -> tuple[dict, list[dict]]:
    header = stream.read(32)
    if len(header) != 32:
        raise ValueError("File is shorter than a MINIDUMP_HEADER")
    signature, version, count, directory_rva, checksum, timestamp, flags = struct.unpack(
        "<IIIIIIQ", header
    )
    if signature != 0x504D444D:
        raise ValueError(f"Not a MINIDUMP file (signature 0x{signature:08x})")
    stream.seek(directory_rva)
    entries = []
    for index in range(count):
        raw = stream.read(12)
        if len(raw) != 12:
            raise ValueError("Truncated minidump stream directory")
        stream_type, size, rva = struct.unpack("<III", raw)
        entries.append(
            {"index": index, "type": stream_type, "name": STREAM_NAMES.get(stream_type, "Unknown"),
             "size": size, "rva": rva}
        )
    return (
        {"version": version, "checksum": checksum, "timestamp": timestamp,
         "flags": flags, "streamCount": count, "directoryRva": directory_rva},
        entries,
    )


def memory64_ranges(stream, directory: list[dict]) -> list[tuple[int, int, int]]:
    entry = next((item for item in directory if item["type"] == 9), None)
    if entry is None:
        return []
    stream.seek(entry["rva"])
    count, data_rva = struct.unpack("<QQ", stream.read(16))
    ranges = []
    current_rva = data_rva
    for _ in range(count):
        start, size = struct.unpack("<QQ", stream.read(16))
        ranges.append((current_rva, current_rva + size, start))
        current_rva += size
    return ranges


def find_offsets(data: mmap.mmap, needle: bytes, limit: int) -> list[int]:
    offsets = []
    position = 0
    while len(offsets) < limit:
        position = data.find(needle, position)
        if position < 0:
            break
        offsets.append(position)
        position += len(needle)
    return offsets


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dump", type=Path)
    parser.add_argument("--find", action="append", default=[], help="exact string to find in memory")
    parser.add_argument("--max-hits", type=int, default=20)
    args = parser.parse_args()

    with args.dump.open("rb") as stream:
        header, directory = read_layout(stream)
        print(f"sizeBytes={args.dump.stat().st_size} version=0x{header['version']:08x} "
              f"timestamp={header['timestamp']} flags=0x{header['flags']:x} streams={header['streamCount']}")
        for item in directory:
            print(f"stream[{item['index']}]={item['name']} type={item['type']} size={item['size']} rva=0x{item['rva']:x}")

        if not args.find:
            return 0
        ranges = memory64_ranges(stream, directory)
        with mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as data:
            for value in args.find:
                needles = [("ascii", value.encode("ascii")), ("utf16le", value.encode("utf-16le"))]
                for encoding, needle in needles:
                    offsets = find_offsets(data, needle, args.max_hits)
                    for offset in offsets:
                        target = next(
                            (start_va + offset - file_start
                             for file_start, file_end, start_va in ranges
                             if file_start <= offset < file_end),
                            None,
                        )
                        target_text = "unmapped" if target is None else f"0x{target:016x}"
                        print(f"match={value!r} encoding={encoding} fileOffset=0x{offset:x} targetVa={target_text}")
                    print(f"matchSummary={value!r} encoding={encoding} hits={len(offsets)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
