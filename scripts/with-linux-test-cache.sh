#!/usr/bin/env bash
# Run a foreground test with private scratch space on the repository drive.
set -eu
(( $# )) || { echo 'Usage: with-linux-test-cache.sh command [args...]' >&2; exit 2; }
repo=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)
parent="$repo/artifacts/linux-test-cache"
mkdir -p -- "$parent"
DUXEL_TEST_CACHE=$(mktemp -d -- "$parent/run.XXXXXXXXXX")
export DUXEL_TEST_CACHE
cleanup() {
    local status=$?
    trap - EXIT
    rm -rf --one-file-system -- "$DUXEL_TEST_CACHE" || exit 1
    exit "$status"
}
trap cleanup EXIT
trap 'exit 129' HUP
trap 'exit 130' INT
trap 'exit 143' TERM
"$@"
