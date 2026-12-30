#!/usr/bin/env python3
"""Build reproducible SHA-256 manifests for the supplied CP2.31 / CP2.5 inputs."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
from pathlib import Path


FILE_SPECS = {
    "CP2.31": [
        ("x64v231/Cyberpunk2077.exe", "game executable", "CP2.31 owner-accepted input"),
        ("x64v231/cyberpunk2077_addresses.json", "version-specific address map", "linker-map tool version not encoded"),
        ("cache231/final.redscripts", "compiled REDscript cache", "CP2.31 owner-accepted input"),
        ("cache231/tweakdb.bin", "compiled base TweakDB cache", "CP2.31 owner-accepted input"),
        ("cache231/tweakdb_ep1.bin", "compiled expansion TweakDB cache", "CP2.31 owner-accepted input"),
        (
            "RED4ext-2380-1-30-0-1773082858/red4ext/RED4ext.dll",
            "RED4ext framework binary",
            "RED4ext 1.30.0 (PE file metadata)",
        ),
    ],
    "CP2.5": [
        ("x64v250/Cyberpunk2077.exe", "game executable", "CP2.5 owner-accepted input"),
        ("x64v250/cyberpunk2077_addresses.json", "version-specific address map", "linker-map tool version not encoded"),
        ("cache250/final.redscripts", "compiled REDscript cache", "CP2.5 owner-accepted input"),
        ("cache250/tweakdb.bin", "compiled base TweakDB cache", "CP2.5 owner-accepted input"),
        ("cache250/tweakdb_ep1.bin", "compiled expansion TweakDB cache", "CP2.5 owner-accepted input"),
        (
            "RED4ext 2380 1.32.3 2026-12-20T00-48Z 3dwHd9KDq/red4ext/RED4ext.dll",
            "RED4ext framework binary",
            "RED4ext 1.32.3 (PE file metadata)",
        ),
    ],
}

TREE_SPECS = {
    "CP2.31": [
        ("redmod231/scripts", "supplied REDscript source tree", "source version label CP2.31; exact REDmod tool version unknown"),
        ("redmod231/tweaks", "supplied TweakDB source tree", "source version label CP2.31; exact REDmod tool version unknown"),
    ],
    "CP2.5": [
        ("redmod25/scripts", "supplied REDscript source tree", "source version label CP2.5; exact REDmod tool version unknown"),
        ("redmod25/tweaks", "supplied TweakDB source tree", "source version label CP2.5; exact REDmod tool version unknown"),
    ],
}


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def source_tree_record(root: Path, relative_path: str, classification: str, version_context: str) -> dict:
    tree = root / relative_path
    if not tree.is_dir():
        raise FileNotFoundError(f"Input tree not found: {tree}")

    entries: list[tuple[str, Path, int]] = []
    for current, dirs, names in os.walk(tree, followlinks=False):
        current_path = Path(current)
        for name in dirs + names:
            candidate = current_path / name
            if candidate.is_symlink():
                raise ValueError(f"Symlink in input tree is not allowed: {candidate}")
        for name in names:
            candidate = current_path / name
            if not candidate.is_file():
                continue
            rel = candidate.relative_to(tree).as_posix()
            entries.append((rel, candidate, candidate.stat().st_size))

    entries.sort(key=lambda entry: entry[0])
    digest = hashlib.sha256()
    total_bytes = 0
    for rel, candidate, size in entries:
        file_digest = sha256_file(candidate)
        canonical = f"{rel}\t{size}\t{file_digest}\n".encode("utf-8")
        digest.update(canonical)
        total_bytes += size

    return {
        "relativePath": relative_path.replace("\\", "/"),
        "classification": classification,
        "toolOrFrameworkVersion": version_context,
        "fileCount": len(entries),
        "totalBytes": total_bytes,
        "treeSha256": digest.hexdigest(),
        "treeDigestFormat": "sha256(sorted UTF-8 lines: relative-path<TAB>size<TAB>file-sha256<LF>)",
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game-version", choices=FILE_SPECS, required=True)
    parser.add_argument("--input-root", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()

    root = args.input_root.resolve(strict=True)
    files = []
    for relative_path, classification, version_context in FILE_SPECS[args.game_version]:
        path = root / relative_path
        if not path.is_file() or path.is_symlink():
            raise FileNotFoundError(f"Input file missing or unsafe: {path}")
        files.append(
            {
                "relativePath": relative_path.replace("\\", "/"),
                "sizeBytes": path.stat().st_size,
                "sha256": sha256_file(path),
                "classification": classification,
                "toolOrFrameworkVersion": version_context,
            }
        )

    manifest = {
        "schemaVersion": 1,
        "gameVersion": args.game_version,
        "inputRoot": root.name,
        "hashAlgorithm": "SHA-256",
        "generator": {
            "path": "tools/build_input_manifest.py",
            "pythonVersion": sys.version.split()[0],
        },
        "files": files,
        "sourceTrees": [
            source_tree_record(root, relative_path, classification, version_context)
            for relative_path, classification, version_context in TREE_SPECS[args.game_version]
        ],
    }

    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(
        json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
    )
    print(f"Wrote {args.output}: {len(files)} files, {len(manifest['sourceTrees'])} source trees")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
