"""Build the runtime script and likely-subtag table from the pinned Unicode inputs."""

import argparse
import gzip
import hashlib
import json
from pathlib import Path
import struct


INPUTS = {
    "Scripts.txt": "9e88f0a677df47311106340be8ede2ecdacd9c1c931831218d2be6d5508e0039",
    "PropertyValueAliases.txt": "440fd3e5460b9bfe31da67b6f923992e1989d31fe2ed91e091c4b8f8e2620bf9",
    "likelySubtags.json": "babe7ac4617def5f5b6821300c8e930b0dd42783a4f982650d667e04975e7a45",
}


def rows(source):
    for line in source.splitlines():
        value = line.partition("#")[0].strip()
        if value:
            yield [column.strip() for column in value.split(";")]


def script_ranges(scripts, aliases):
    names = {row[2]: row[1] for row in rows(aliases) if row[0] == "sc"}
    ranges = []
    for interval, name in rows(scripts):
        script = names[name]
        if script in {"Zyyy", "Zinh", "Zzzz"}:
            continue
        start, separator, end = interval.partition("..")
        ranges.append((int(start, 16), int(end if separator else start, 16), script))
    ranges.sort()
    merged = []
    for start, end, script in ranges:
        if merged and merged[-1][1] + 1 == start and merged[-1][2] == script:
            merged[-1] = (merged[-1][0], end, script)
        else:
            if merged and start <= merged[-1][1]:
                raise ValueError("Unicode script ranges overlap")
            merged.append((start, end, script))
    return merged


def locale_scripts(source):
    result = {}
    for tag, maximized in json.loads(source)["supplemental"]["likelySubtags"].items():
        fields = tag.split("-")
        if len(fields) > 2 or (len(fields) == 2 and len(fields[1]) == 4):
            continue
        result[tag] = maximized.split("-")[1]
    return sorted(result.items())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input_dir", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    texts = {}
    for name, expected in INPUTS.items():
        value = (args.input_dir / name).read_bytes()
        if hashlib.sha256(value).hexdigest() != expected:
            raise ValueError(f"{name} differs from the pinned input")
        texts[name] = value.decode("utf-8")

    ranges = script_ranges(texts["Scripts.txt"], texts["PropertyValueAliases.txt"])
    locales = locale_scripts(texts["likelySubtags.json"])
    contents = bytearray(b"DLS1" + struct.pack("<II", len(ranges), len(locales)))
    for start, end, script in ranges:
        contents += struct.pack("<II4s", start, end, script.encode("ascii"))
    for tag, script in locales:
        contents += bytes([len(tag)]) + tag.encode("ascii") + script.encode("ascii")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("wb") as output:
        with gzip.GzipFile(filename="", fileobj=output, mode="wb", mtime=0) as compressed:
            compressed.write(contents)
    print(f"{len(ranges)} script ranges, {len(locales)} locale entries; {args.output.stat().st_size} bytes")


if __name__ == "__main__":
    main()
