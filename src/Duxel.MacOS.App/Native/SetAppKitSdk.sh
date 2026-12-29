#!/usr/bin/env bash
# AppKit picks its compatibility behaviour from the main Mach-O image.
# Operate only on a generated apphost or a new unsigned bundle copy.
set -euo pipefail
host=$1
[[ -f $host && ! -L $host ]] || { echo "Expected a generated apphost at $host" >&2; exit 1; }
if [[ $# -gt 1 ]]; then
    sdk=$(xcrun vtool -show-build "$2" | awk '$1 == "sdk" {print $2}')
else
    sdk=$(xcrun --sdk macosx --show-sdk-version)
fi
info=$(xcrun vtool -show-build "$host")
min=$(awk '$1 == "minos" {print $2}' <<<"$info")
current=$(awk '$1 == "sdk" {print $2}' <<<"$info")
version='^[0-9]+(\.[0-9]+){0,2}$'
if [[ ! $sdk =~ $version || ! $current =~ $version || ! $min =~ $version ]]; then
    echo "Expected a single macOS apphost with an LC_BUILD_VERSION command." >&2
    exit 1
fi
# Keep the apphost's deployment target. Never downgrade a newer SDK or
# opt into an appearance newer than the SDK used for the AppKit bridge.
if (( ${sdk%%.*} < 26 || ${current%%.*} >= ${sdk%%.*} )); then exit 0; fi
tmp=$(mktemp "$host.XXXXXX")
trap 'rm -f "$tmp" "$tmp.input"' EXIT
cp "$host" "$tmp.input"
if codesign -d "$tmp.input" >/dev/null 2>&1; then
    codesign --remove-signature "$tmp.input"
fi
xcrun vtool -set-build-version macos "$min" "$sdk" -replace -output "$tmp" "$tmp.input"
chmod 755 "$tmp"
codesign --force -s - "$tmp"
codesign --verify --strict "$tmp"
mv -f "$tmp" "$host"
