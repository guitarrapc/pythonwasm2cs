#!/usr/bin/env bash
# Downloads python.wasm (CPython built for wasm32-wasip1 by wasmify, with the embedding API of
# python-wasm's py.h) and python_stdlib.zip (the trimmed Lib/ tree) from python-wasm's release
# PYTHON_WASM_VERSION, checks their digests, and translates the module into C# with wasm2cs into
# src/PythonWasm2Cs/Generated (class PythonModule). The standard library archive goes to
# src/PythonWasm2Cs/stdlib.zip, which the PythonWasm2Cs assembly embeds (PythonStdlib). Both outputs are committed.
# WASM2CS_OUTLINE=16000 outlines large blocks and loops (for builds that run on the JIT only).
set -euo pipefail

PYTHON_WASM_REPO=${PYTHON_WASM_REPO:-goccy/python-wasm}
PYTHON_WASM_VERSION=${PYTHON_WASM_VERSION:-v0.3.0}
PYTHON_WASM_ASSET=${PYTHON_WASM_ASSET:-python.wasm}
PYTHON_WASM_SHA256=${PYTHON_WASM_SHA256:-ddfccaf4aa5339d2cc09a3e9f0eb15dc3499f9561ab7285239a3ca66f084946b}
PYTHON_STDLIB_ASSET=${PYTHON_STDLIB_ASSET:-python_stdlib.zip}
PYTHON_STDLIB_SHA256=${PYTHON_STDLIB_SHA256:-da5660664fedea7d9be4e93f5476f819e3d44b7a0e4a81a822b04ac1a96862a2}

root=$(cd "$(dirname "$0")/.." && pwd)
cache="$root/.cache"
dir="$cache/$PYTHON_WASM_VERSION"
out="$root/src/PythonWasm2Cs/Generated"

digest() { (command -v sha256sum >/dev/null && sha256sum "$1" || shasum -a 256 "$1") | cut -d' ' -f1; }
# fetch ASSET SHA256: downloads an asset of the release into the cache once and checks its digest.
fetch() {
	local file="$dir/$1"
	if [ ! -f "$file" ]; then
		mkdir -p "$dir"
		curl -fSL --proto '=https' --tlsv1.2 -o "$file.download" \
			"https://github.com/$PYTHON_WASM_REPO/releases/download/$PYTHON_WASM_VERSION/$1"
		mv "$file.download" "$file"
	fi
	local sum
	sum=$(digest "$file")
	if [ "$sum" != "$2" ]; then
		echo "gen-python: $file has digest $sum, expected $2" >&2
		exit 1
	fi
}
fetch "$PYTHON_WASM_ASSET" "$PYTHON_WASM_SHA256"
fetch "$PYTHON_STDLIB_ASSET" "$PYTHON_STDLIB_SHA256"

wasm2cs="$root/external/wasm2cs"
if [ ! -f "$wasm2cs/src/Wasm2Cs.Cli/Wasm2Cs.Cli.csproj" ]; then
	echo "gen-python: wasm2cs is missing: run git submodule update --init" >&2
	exit 1
fi
dotnet build "$wasm2cs/src/Wasm2Cs.Cli" -c Release -v quiet -nologo -o "$cache/wasm2cs" >/dev/null
rm -rf "$out"
mkdir -p "$out"
dotnet "$cache/wasm2cs/Wasm2Cs.Cli.dll" \
	-i "$dir/$PYTHON_WASM_ASSET" -o "$out" \
	-n PythonWasm2Cs -c PythonModule \
	--wasi --data resource --stack-checks --inline-hint 48 \
	--outline "${WASM2CS_OUTLINE:-0}"
echo "$PYTHON_WASM_SHA256" > "$out/python.wasm.sha256"
cp "$dir/$PYTHON_STDLIB_ASSET" "$root/src/PythonWasm2Cs/stdlib.zip"
