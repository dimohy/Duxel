#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
if [[ $(uname -s) != Darwin ]]; then
    echo 'Run this launcher on macOS.' >&2
    exit 1
fi
args=(-c Release -f "${DUXEL_FRAMEWORK:-net11.0}")
if (( $# )); then
    args+=(-p:DuxelGalleryVerification=true)
    case "$1" in
        --verify-style|--verify-live-style|--verify-motion|--verify-input|--verify-relative-pointer|--verify-minimized|--verify-hidden-window|--verify-stage-manager|--verify-panels|--exercise-pages|--exercise-variants|--inspect-controls|--record-preview)
            args+=(-p:DuxelMacInputTests=true)
            ;;
    esac
fi
exec dotnet run --project samples/Duxel.Gallery.MacOS "${args[@]}" -- "$@"
