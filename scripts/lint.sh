#!/usr/bin/env bash
# Compile the WPF application and the tests with warnings as errors, side by side.
set -uo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
out=$(mktemp) || exit 1
trap 'rm -f "$out"' EXIT
build() { "$root/scripts/dotnet.sh" build "$1" --no-incremental -warnaserror; }
build "$root/tools/WpfBuildCheck/WpfBuildCheck.csproj" >"$out" 2>&1 &
app=$!
build "$root/Reversi4ColorWpf.Tests/Reversi4ColorWpf.Tests.csproj"
tests_status=$?
wait "$app"
app_status=$?
cat "$out"
if ((app_status)); then exit "$app_status"; fi
exit "$tests_status"
