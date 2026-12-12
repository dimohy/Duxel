"""Import reproducible pattern data from the pinned Android 16 source trees."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys


TAG = "android-16.0.0_r1"
PATTERNS_COMMIT = "06f67736e3d278a05d704e993b20c1467d1433eb"
MINIKIN_COMMIT = "1e1d5d137d487df875d7db69b5ff24e7d0291612"
JNI_SHA256 = "a7c0f844ad89c1f8639d306cb04c6fc1fba08a49d940fb093d6defffe12ce9f6"
PATTERN_REPO = "https://android.googlesource.com/platform/external/hyphenation-patterns"
MINIKIN_REPO = "https://android.googlesource.com/platform/frameworks/minikin"
JNI_PATH = "core/jni/android_text_Hyphenator.cpp"
BASE_REPO = "https://android.googlesource.com/platform/frameworks/base"


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args])


def source_bytes(root, path):
    return git(root, "show", f"HEAD:{path}")


def digest(data):
    return hashlib.sha256(data).hexdigest()


def read_registration(path):
    content = path.read_bytes()
    if digest(content) != JNI_SHA256:
        raise ValueError("Hyphenator registration differs from the pinned Android 16 source")
    source = content.decode("utf-8")
    constants = dict(re.findall(r"constexpr int (INDIC_MIN_\w+) = (\d+);", source))
    registrations = {}
    for locale, prefix, suffix in re.findall(r'^\s+addHyphenator\("([^"]+)", (\w+), (\w+)\);', source, re.M):
        registrations[locale] = (int(constants.get(prefix, prefix)), int(constants.get(suffix, suffix)))
    aliases = dict(re.findall(r'^\s+addHyphenatorAlias\("([^"]+)", "([^"]+)"\);', source, re.M))
    if len(registrations) != 53 or len(aliases) != 26 or set(aliases.values()) - registrations.keys():
        raise ValueError("The pinned Android 16 registrations or aliases are incomplete")
    return registrations, aliases


def import_dictionary(root, minikin, stage, patterns, entry):
    locale, (prefix, suffix) = entry
    stem = "hyph-" + locale.lower()
    source = patterns[stem]
    locale_dir = stage / locale
    locale_dir.mkdir(parents=True)
    sources = {}
    build_file = source_bytes(root, source.parent / "Android.bp").decode("utf-8")
    declared_notices = [
        filename
        for block in re.findall(r"license_text:\s*\[(.*?)\]", build_file, re.S)
        for filename in re.findall(r'"([^"]+)"', block)
    ]
    if not declared_notices or any(PurePosixPath(name).name != name for name in declared_notices):
        raise ValueError(f"No usable upstream notice paths for {locale}")
    for name in (stem + ".pat.txt", stem + ".hyp.txt", stem + ".chr.txt", stem + ".lic.txt", *declared_notices):
        upstream = source.parent / name
        content = source_bytes(root, upstream)
        (locale_dir / name).write_bytes(content)
        sources[name] = digest(content)
    binary = stem + ".hyb"
    output = stage / "Dictionaries" / binary
    subprocess.run([sys.executable, str(minikin / "tools/mk_hyb_file.py"), str(locale_dir / source.name), str(output)], check=True)
    print(f"{locale}: {output.stat().st_size} bytes", flush=True)
    return {
        "locale": locale,
        "minimumPrefix": prefix,
        "minimumSuffix": suffix,
        "sourceDirectory": str(source.parent),
        "notices": [stem + ".lic.txt", *declared_notices],
        "sourceSha256": sources,
        "binary": binary,
        "binarySha256": digest(output.read_bytes()),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("patterns", type=Path)
    parser.add_argument("minikin", type=Path)
    parser.add_argument("registration", type=Path)
    parser.add_argument("output", type=Path, help="New directory for verified assets")
    options = parser.parse_args()
    for root, expected in ((options.patterns, PATTERNS_COMMIT), (options.minikin, MINIKIN_COMMIT)):
        if git(root, "rev-parse", "HEAD").decode().strip() != expected or git(root, "status", "--porcelain"):
            raise ValueError(f"{root} must be the clean pinned revision {expected}")
    registrations, aliases = read_registration(options.registration)
    # Minikin installs aliases after loading patterns. The Amharic entry is
    # replaced by und-Ethi, and the pinned data tree has no hyph-am pattern.
    shadowed = sorted(registrations.keys() & aliases.keys())
    effective = {name: lengths for name, lengths in registrations.items() if name not in aliases}
    pattern_paths = {}
    for name in git(options.patterns, "ls-tree", "--name-only", "-r", "HEAD").decode().splitlines():
        if not name.endswith(".pat.txt"):
            continue
        path = PurePosixPath(name)
        stem = path.name.removesuffix(".pat.txt")
        if stem in pattern_paths:
            raise ValueError(f"Ambiguous source for {stem}")
        pattern_paths[stem] = path
    if missing := {"hyph-" + name.lower() for name in effective} - pattern_paths.keys():
        raise ValueError(f"Missing upstream source for {sorted(missing)}")
    stage = options.output.resolve()
    (stage / "Dictionaries").mkdir(parents=True, exist_ok=False)
    with ThreadPoolExecutor(max_workers=6) as pool:
        def load(entry):
            return import_dictionary(options.patterns, options.minikin, stage, pattern_paths, entry)

        dictionaries = list(pool.map(load, effective.items()))
    manifest = {
        "androidTag": TAG,
        "registration": f"{BASE_REPO}/+/{TAG}/{JNI_PATH}",
        "patternsCommit": PATTERNS_COMMIT,
        "minikinCompiler": f"{MINIKIN_REPO}/+/{MINIKIN_COMMIT}/tools/mk_hyb_file.py",
        "patternsRepository": f"{PATTERN_REPO}/+/{PATTERNS_COMMIT}/",
        "shadowedRegistrations": shadowed,
        "aliases": aliases,
        "dictionaries": dictionaries,
    }
    (stage / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"Verified {len(dictionaries)} compiled dictionaries and {len(aliases)} aliases.")


if __name__ == "__main__":
    main()
