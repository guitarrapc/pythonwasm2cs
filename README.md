# pythonwasm2cs

[![CI](https://github.com/guitarrapc/pythonwasm2cs/actions/workflows/ci.yml/badge.svg)](https://github.com/guitarrapc/pythonwasm2cs/actions/workflows/ci.yml)

CPython 3.14.6 as [python-wasm](https://github.com/goccy/python-wasm) builds
it for WebAssembly, translated into C# by
[wasm2cs](https://github.com/guitarrapc/wasm2cs): the `PythonWasm2Cs` project.
It is the .NET counterpart of
[pythonwasm2go](https://github.com/goccy/pythonwasm2go), and what
[cs-python](https://github.com/guitarrapc/cs-python) runs on. It is published
as the NuGet package `PythonWasm2Cs`.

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

## Package

```sh
dotnet add package PythonWasm2Cs
```

The package holds, for `net11.0`:

- `PythonWasm2Cs.dll` with the standard library archive inside, and the
  `Wasm2Cs.Runtime.dll` and `Wasm2Cs.Wasi.dll` it was generated against
  (wasm2cs is not a package of its own);
- ReadyToRun images of the three for `linux-x64` and `linux-arm64`, so that a
  program under the JIT starts from native code there; other platforms compile
  the IL;
- wasm2cs's guard helper for `linux-x64`, `linux-arm64`, `osx-arm64` and
  `osx-x64`, which turns a fault in the interpreter's guarded memory into a
  trap, and the targets that link it into a NativeAOT binary (Windows needs no
  helper);
- `LICENSE`, `THIRD-PARTY.md` and `licenses/`.

A project that references `LinuxWasm2Cs` too gets `Wasm2Cs.Runtime.dll` and
`Wasm2Cs.Wasi.dll` from both packages; that combination is not supported until
wasm2cs's runtime is a package of its own.

From source, reference `src/PythonWasm2Cs/PythonWasm2Cs.csproj` and the two
wasm2cs projects under `external/wasm2cs/src`, as
`tests/PythonWasm2Cs.Tests` does.

### Releases

Pushing the tag `v<Version>` (the `<Version>` of
`src/PythonWasm2Cs/PythonWasm2Cs.csproj`) publishes the package on nuget.org
and a GitHub release, which also carries `pythonwasm2cs.sha256`. No API key is
stored: the release job trades its OIDC token for a short-lived key under a
nuget.org trusted publishing policy for this repository's `ci.yml`, for the
account named by the `SYNCED_NUGET_USER` secret. A version on nuget.org cannot
be replaced.

The job signs a SLSA build-provenance attestation of the `.nupkg` and
`pythonwasm2cs.sha256`; check a downloaded release asset with

```sh
gh attestation verify PythonWasm2Cs.<version>.nupkg -R guitarrapc/pythonwasm2cs \
  --signer-workflow guitarrapc/pythonwasm2cs/.github/workflows/ci.yml --source-ref refs/tags/v<version>
```

nuget.org adds its repository signature to the package it serves, which changes
the file, so verify the GitHub release's copy.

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
scripts/build-guard.sh && dotnet pack src/PythonWasm2Cs -c Release -o artifacts && scripts/package-smoke.sh
```

- `verify-attestation.sh` — `python.wasm` and `python_stdlib.zip` carry a SLSA
  build-provenance attestation signed by python-wasm's `release.yml`; each
  bundle is fetched from GitHub's public attestations API by the file's digest
  and checked offline with `gh attestation verify --bundle`. No token needed.
- `gen-python.sh` — both files match their pinned SHA-256.
- `verify-generated.sh` — the generated code matches `pythonwasm2cs.sha256`,
  file by file, and nothing else is there.
- `PythonWasm2Cs.Tests` — the interpreter starts on the archive beside it,
  evaluates Python and sees no file of the host.
- `package-smoke.sh` — a program with a `PackageReference` to the packed
  `.nupkg` runs Python, under the JIT and as a NativeAOT binary.

CI runs these, checks that `gen-python.sh` gives the committed code and
archive byte for byte, and packs the package on every push and pull request.
It runs the tests and the package's smoke test on linux-arm64, macOS (arm64)
and Windows (x64) as well.

## License

The translated interpreter and the standard library archive are derivative
works of CPython and keep its license, the Python Software Foundation License
Agreement ([LICENSE](LICENSE)). [THIRD-PARTY.md](THIRD-PARTY.md) gives the
summary of changes that agreement asks for and names what else the interpreter
carries (the libraries CPython bundles, the C and C++ runtime it is linked
with, python-wasm's and wasmify's code), with the texts in
[licenses/](licenses). The scripts, project files and tests written here are
MIT licensed ([LICENSE-MIT](LICENSE-MIT)).
