#!/usr/bin/env bash
# Runs Python on the packed PythonWasm2Cs (artifacts/PythonWasm2Cs.<version>.nupkg, from
# `dotnet pack src/PythonWasm2Cs -c Release -o artifacts`) as a consumer gets it: a program
# with a PackageReference (tests/PackageSmoke), under the JIT and as a NativeAOT binary.
#
#   scripts/package-smoke.sh            both
#   scripts/package-smoke.sh jit        the JIT only
#   scripts/package-smoke.sh aot        NativeAOT only (needs clang or gcc)
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)
shopt -s nullglob
packages=("$root"/artifacts/PythonWasm2Cs.*.nupkg)
[ ${#packages[@]} -eq 1 ] || { echo "package-smoke: expected one artifacts/PythonWasm2Cs.*.nupkg, found ${#packages[@]}" >&2; exit 1; }
version=$(basename "${packages[0]}" .nupkg)
version=${version#PythonWasm2Cs.}
project="$root/tests/PackageSmoke"
# Build output and the restored package go under .cache/package-smoke, emptied first: the
# package is read from artifacts/ again, not from an earlier run's copy.
out="$root/.cache/package-smoke"
rm -rf "${root:?}/.cache/package-smoke"

case "$(uname -s)-$(uname -m)" in
	Linux-x86_64) rid=linux-x64 ;;
	Linux-aarch64) rid=linux-arm64 ;;
	Darwin-arm64) rid=osx-arm64 ;;
	Darwin-x86_64) rid=osx-x64 ;;
	*) rid=win-x64 ;;
esac

mode=${1:-all}
if [ "$mode" = all ] || [ "$mode" = jit ]; then
	dotnet publish "$project" -c Release -p:PythonWasm2CsVersion="$version" --artifacts-path "$out/build-jit" -o "$out/jit"
	dotnet "$out/jit/PackageSmoke.dll"
	# The guard helper of the package, where it carries one for this RID, is next to the program.
	ls "$out/jit/runtimes/$rid/native" 2>/dev/null || echo "package-smoke: no guard helper for $rid in the package"
fi
if [ "$mode" = all ] || [ "$mode" = aot ]; then
	dotnet publish "$project" -c Release -r "$rid" -p:PublishAot=true -p:PythonWasm2CsVersion="$version" --artifacts-path "$out/build-aot" -o "$out/aot"
	"$out/aot/PackageSmoke"
fi
