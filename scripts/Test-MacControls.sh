#!/usr/bin/env bash
# Compare Duxel's light and dark controls to a separate, composited AppKit window.
set -euo pipefail
usage() {
    echo "Usage on macOS 27: bash $0 <new output directory> [--inactive] [--readback] | <new output directory> --focus | <new output directory> --typography" >&2
    exit 1
}
if [[ $(uname -s) != Darwin || $# -lt 1 || $# -gt 3 ]]; then usage; fi
directory=$1
shift
probe=--verify-live-style
inactive=false
focus=false
typography=false
for option in "$@"; do
    case "$option" in
        --typography) [[ $# == 1 ]] || usage; typography=true ;;
        --focus) [[ $# == 1 ]] || usage; focus=true ;;
        --readback) [[ $probe == --verify-live-style ]] || usage; probe=--verify-style ;;
        --inactive) [[ $inactive == false ]] || usage; inactive=true ;;
        *) usage ;;
    esac
done
set --
if [[ $inactive == true ]]; then set -- --inactive; fi
if [[ $focus == true ]]; then set -- --focus; probe=--verify-input; fi
if [[ $typography == true ]]; then probe=--verify-input; fi
if [[ ${DUXEL_VERIFY_APPKIT:-0} != 0 ]]; then
    echo "Unset DUXEL_VERIFY_APPKIT to measure Duxel's own drawing." >&2
    exit 1
fi
root=$(cd "$(dirname "$0")/.." && pwd)
tests="$root/tests/Duxel.MacOS.App.Tests"
sdk=$(xcrun --sdk macosx --show-sdk-version)
if [[ ${sdk%%.*} -lt 27 ]]; then
    echo "The reference controls require the macOS 27 SDK." >&2
    exit 1
fi
verification_bundle=
if [[ -n ${DUXEL_MAC_VERIFY_APP:-} ]]; then
    # A locally built Gallery bundle with DuxelGalleryVerification=true.
    verification_bundle=$(cd "$DUXEL_MAC_VERIFY_APP" && pwd)
    bin="$verification_bundle/Contents/MacOS"
    test -x "$bin/Duxel.Gallery.MacOS"
    for image in "$bin/Duxel.Gallery.MacOS" "$bin/libDuxelMac.dylib"; do
        built=$(xcrun vtool -show-build "$image" | awk '$1 == "sdk" {print $2}')
        if [[ ${built%%.*} != "${sdk%%.*}" ]]; then
            echo "$image was built with SDK $built, expected macOS SDK $sdk." >&2
            exit 1
        fi
    done
else
    command -v dotnet >/dev/null
fi
mkdir "$directory"
out=$(cd "$directory" && pwd)
printf '%s\n' "$probe" >"$out/capture-mode.txt"
reference="$out/AppKit Reference.app"
mkdir -p "$reference/Contents/MacOS" "$out/reference" "$out/duxel"
target="$(uname -m)-apple-macosx27.0"
xcrun --sdk macosx swiftc -target "$target" -O "$tests/CompareControls.swift" -o "$out/compare"
capture_input() {
    local group=$1 capture=$2
    shift 2
    if [[ -n $verification_bundle ]]; then
        open -nW --stdout "$capture.out" --stderr "$capture.err" "$verification_bundle" --args "$probe" "$capture" "$group" "$@"
    else
        bash "$root/run-gallery-macos.sh" "$probe" "$capture" "$group" "$@" >"$capture.out" 2>"$capture.err" ||
            { cat "$capture.err" >&2; exit 1; }
    fi
    grep -Eq '^PASS [1-9][0-9]* native checks\.' "$capture.out" || { cat "$capture.err" >&2; exit 1; }
    grep -Fxq "GROUP $group host active=True" "$capture.out" ||
        { echo "The Gallery window was inactive during the $group test." >&2; exit 1; }
}
if [[ $typography == true ]]; then
    for language in ko en ja zh-Hans; do
        capture="$out/duxel/$language"
        capture_input typography "$capture" "$language"
        "$out/compare" --typography "$capture" | tee "$out/scores-$language.tsv"
    done
    exit 0
fi
xcrun --sdk macosx swiftc -target "$target" -O "$tests/SampleControls.swift" -o "$reference/Contents/MacOS/SampleControls"
plist="$reference/Contents/Info.plist"
plutil -create xml1 "$plist"
plutil -insert CFBundleIdentifier -string dev.duxel.controlreference "$plist"
plutil -insert CFBundleName -string "Duxel AppKit Reference" "$plist"
plutil -insert CFBundleExecutable -string SampleControls "$plist"
plutil -insert CFBundlePackageType -string APPL "$plist"
codesign -s - "$reference"
launch=-nW
if [[ ${1:-} == --inactive ]]; then launch=-gnW; fi
open "$launch" --stdout "$out/reference/native.tsv" --stderr "$out/reference/appkit.log" "$reference" --args "$out/reference" "$@"
if [[ $focus == true ]]; then
    # open -W waits for the application but does not propagate its exit code.
    for scheme in light dark; do
        for state in idle focus type blur; do
            if [[ ! -s "$out/reference/appkit-$scheme-$state.png" ]]; then
                cat "$out/reference/appkit.log" >&2
                echo "Missing AppKit focus capture for $scheme $state." >&2
                exit 1
            fi
        done
    done
    # Capture all three layouts of the common text field, including the
    # row below the live value and the shared theme comparison.
    capture_input sidebar "$out/duxel/sidebar"
    "$out/compare" "$out/reference" "$out/duxel" --focus | tee "$out/scores.tsv"
    exit 0
fi
for scheme in light dark; do
    test -s "$out/reference/appkit-$scheme.png" || { cat "$out/reference/appkit.log" >&2; exit 1; }
    capture="$out/duxel/$scheme"
    if [[ -n $verification_bundle ]]; then
        open -nW --stdout "$capture.out" --stderr "$capture.err" "$verification_bundle" --args "$probe" "$capture.png" "$scheme" "$@"
    else
        bash "$root/run-gallery-macos.sh" "$probe" "$capture.png" "$scheme" "$@" >"$capture.out" 2>"$capture.err" ||
            { cat "$capture.err" >&2; exit 1; }
    fi
    test -s "$capture.png" || { cat "$capture.err" >&2; exit 1; }
    grep -qx 'renderer=Duxel' "$capture.out" || { echo "Missing Duxel renderer identity." >&2; exit 1; }
    if [[ $probe == --verify-live-style ]]; then
        grep -Eq '^window controls=0 drawingLayers=[1-9][0-9]*$' "$capture.out" ||
            { echo "Expected Duxel drawing layers and no native controls." >&2; exit 1; }
    fi
done
"$out/compare" "$out/reference" "$out/duxel" "$@" | tee "$out/scores.tsv"
