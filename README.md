# pythonwasm2cs

[![CI](https://github.com/guitarrapc/pythonwasm2cs/actions/workflows/ci.yml/badge.svg)](https://github.com/guitarrapc/pythonwasm2cs/actions/workflows/ci.yml)

CPython 3.14.6 as [python-wasm](https://github.com/goccy/python-wasm) builds
it for WebAssembly, translated into C# by
[wasm2cs](https://github.com/guitarrapc/wasm2cs): the `PythonWasm2Cs` project.
It is the .NET counterpart of
[pythonwasm2go](https://github.com/goccy/pythonwasm2go), and what
[cs-python](https://github.com/guitarrapc/cs-python) runs on.

`scripts/gen-python.sh` downloads `python.wasm` and `python_stdlib.zip` of a
python-wasm release, checks their SHA-256, and translates the module with
wasm2cs at the tag the `external/wasm2cs` submodule points at. The generated
code (`src/PythonWasm2Cs/Generated`) and the standard library archive
(`src/PythonWasm2Cs/stdlib.zip`) are committed, and `pythonwasm2cs.sha256` is
the manifest of the generated files.

## What it holds

| Type | What it is |
|---|---|
| `PythonWasm2Cs.PythonModule` | the interpreter: every export of `python.wasm` is a method. They are python-wasm's embedding API (`py.h`), framed by the wasmify bridge. |
| `PythonModule.WasiImports` | the module's WASI imports, implemented by `Wasm2Cs.Wasi`: no file, network or process spawn unless its `WasiConfig` grants one |
| `PythonWasm2Cs.PythonStdlib` | `OpenZip()`: the trimmed `Lib/` tree the interpreter needs on its file system |

This is the raw module. For an API to embed Python with (instances, typed
values, sandbox configuration), use
[cs-python](https://github.com/guitarrapc/cs-python).
`tests/PythonWasm2Cs.Tests` shows the calls a host makes: instantiate,
`_initialize`, `wasm_init`, then `py_new` and `py_eval`.

No NuGet package is published yet; cs-python references the project through a
submodule.

## Updating

Set `PYTHON_WASM_VERSION`, `PYTHON_WASM_SHA256` and `PYTHON_STDLIB_SHA256` in
`scripts/gen-python.sh` to the python-wasm release (or move the
`external/wasm2cs` submodule to a wasm2cs release tag,
`git -C external/wasm2cs checkout vX.Y.Z`), then:

```sh
git submodule update --init          # fetch wasm2cs
scripts/verify-attestation.sh        # check the release's build provenance (needs curl, jq, gh)
scripts/gen-python.sh                # download the module, verify it, and translate it
scripts/verify-generated.sh --update # record the generated code's digests in pythonwasm2cs.sha256
```

Commit `src/PythonWasm2Cs/Generated`, `src/PythonWasm2Cs/stdlib.zip` and
`pythonwasm2cs.sha256` with the change that moved the release or the
submodule. When the CPython version changes, update
`PythonStdlib.PythonVersion`, [LICENSE](LICENSE) and
[THIRD-PARTY.md](THIRD-PARTY.md) with it.

## Verifying

```sh
scripts/verify-attestation.sh && scripts/gen-python.sh && scripts/verify-generated.sh
dotnet test PythonWasm2Cs.slnx -c Release
```

- `verify-attestation.sh` — `python.wasm` and `python_stdlib.zip` carry a SLSA
  build-provenance attestation signed by python-wasm's `release.yml`; each
  bundle is fetched from GitHub's public attestations API by the file's digest
  and checked offline with `gh attestation verify --bundle`. No token needed.
- `gen-python.sh` — both files match their pinned SHA-256.
- `verify-generated.sh` — the generated code matches `pythonwasm2cs.sha256`,
  file by file, and nothing else is there.
- `PythonWasm2Cs.Tests` — the interpreter starts on the archive beside it and
  evaluates Python.

CI runs these and checks that `gen-python.sh` gives the committed code and
archive byte for byte, on every push and pull request.

## License

The translated interpreter and the standard library archive are derivative
works of CPython and keep its license, the Python Software Foundation License
Agreement ([LICENSE](LICENSE)). [THIRD-PARTY.md](THIRD-PARTY.md) gives the
summary of changes that agreement asks for and names what else the interpreter
carries (the libraries CPython bundles, the C and C++ runtime it is linked
with, python-wasm's and wasmify's code), with the texts in
[licenses/](licenses). The scripts, project files and tests written here are
MIT licensed ([LICENSE-MIT](LICENSE-MIT)).
