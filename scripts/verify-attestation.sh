#!/usr/bin/env bash
# Checks the provenance of what gen-python.sh translates and embeds: python.wasm and
# python_stdlib.zip of python-wasm's release carry a SLSA build-provenance attestation signed by
# python-wasm's own release workflow. Each attestation bundle is fetched anonymously from GitHub's
# public attestations API by the file's SHA-256 and verified offline with
# `gh attestation verify --bundle` (no GitHub token), and the files have gen-python.sh's pinned
# digests. Needs curl, jq and gh. The release and digests are gen-python.sh's, or the same
# environment variables.
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)
# gen-python.sh's PYTHON_* defaults (lines VAR=${VAR:-value}), unless the environment sets them.
eval "$(grep -E '^PYTHON_[A-Z0-9_]+=\$\{PYTHON_[A-Z0-9_]+:-.*\}$' "$root/scripts/gen-python.sh")"
PYTHON_WASM_WORKFLOW=${PYTHON_WASM_WORKFLOW:-$PYTHON_WASM_REPO/.github/workflows/release.yml}

dir="$root/.cache/$PYTHON_WASM_VERSION"
mkdir -p "$dir"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

digest() { (command -v sha256sum >/dev/null && sha256sum "$1" || shasum -a 256 "$1") | cut -d' ' -f1; }
for pin in "$PYTHON_WASM_ASSET:$PYTHON_WASM_SHA256" "$PYTHON_STDLIB_ASSET:$PYTHON_STDLIB_SHA256"; do
	asset=${pin%%:*}
	file="$dir/$asset"
	if [ ! -f "$file" ]; then
		curl -fsSL --proto '=https' --tlsv1.2 -o "$file.download" \
			"https://github.com/$PYTHON_WASM_REPO/releases/download/$PYTHON_WASM_VERSION/$asset"
		mv "$file.download" "$file"
	fi
	sum=$(digest "$file")
	[ "$sum" = "${pin#*:}" ] || { echo "verify-attestation: $asset has digest $sum, gen-python.sh pins ${pin#*:}" >&2; exit 1; }
	echo "==> fetching the attestation of $asset (sha256:$sum)"
	curl -fsSL --proto '=https' --tlsv1.2 \
		"https://api.github.com/repos/$PYTHON_WASM_REPO/attestations/sha256:$sum" |
		jq -c '.attestations[].bundle' > "$tmp/$asset.jsonl"
	[ -s "$tmp/$asset.jsonl" ] || { echo "verify-attestation: $asset has no attestation" >&2; exit 1; }
	echo "==> verifying $asset (signer $PYTHON_WASM_WORKFLOW)"
	GH_TOKEN='' GITHUB_TOKEN='' gh attestation verify "$file" \
		-R "$PYTHON_WASM_REPO" \
		--bundle "$tmp/$asset.jsonl" \
		--signer-workflow "$PYTHON_WASM_WORKFLOW" \
		--deny-self-hosted-runners >/dev/null
done
# The committed copy of the standard library is the verified one.
if [ -f "$root/src/PythonWasm2Cs/stdlib.zip" ]; then
	sum=$(digest "$root/src/PythonWasm2Cs/stdlib.zip")
	[ "$sum" = "$PYTHON_STDLIB_SHA256" ] || { echo "verify-attestation: src/PythonWasm2Cs/stdlib.zip has digest $sum, gen-python.sh pins $PYTHON_STDLIB_SHA256" >&2; exit 1; }
fi
echo "==> $PYTHON_WASM_ASSET and $PYTHON_STDLIB_ASSET come from the attested $PYTHON_WASM_VERSION build of $PYTHON_WASM_REPO"
