# pythonwasm2cs

wasm2cs sources for python.wasm — a build of
[CPython](https://github.com/python/cpython) 3.14.6 transpiled to C# by
[wasm2cs](https://github.com/guitarrapc/wasm2cs), consumed by
[cs-python](https://github.com/guitarrapc/cs-python). The .NET counterpart of
[pythonwasm2go](https://github.com/goccy/pythonwasm2go).

`python.wasm` and its standard library are released by
[python-wasm](https://github.com/goccy/python-wasm). `scripts/gen-python.sh`
downloads them, verifies them against their pinned SHA-256 (and
`scripts/verify-attestation.sh` against the upstream GitHub SLSA attestation),
and translates the module in place.

```sh
dotnet add package PythonWasm2Cs
```

## What it holds

| Type | What it is |
|---|---|
| `PythonWasm2Cs.PythonModule` | the interpreter: every export of `python.wasm` is a method |
| `PythonModule.WasiImports` | the module's WASI imports: no file, network or process unless its `WasiConfig` grants one |
| `PythonWasm2Cs.PythonStdlib` | `OpenZip()`: the standard library the interpreter needs on its file system |

The package also carries the wasm2cs runtime the code was generated against
(`Wasm2Cs.Runtime`, `Wasm2Cs.Wasi`).

## License

The generated code (`src/PythonWasm2Cs/Generated`) and the standard library
archive (`src/PythonWasm2Cs/stdlib.zip`) are derivative works of CPython, so
they are distributed under CPython's license — the Python Software Foundation
License Agreement — reproduced in full in [LICENSE](./LICENSE). CPython is
Copyright (c) 2001-present Python Software Foundation; All Rights Reserved.
See <https://docs.python.org/3/license.html>.

[THIRD-PARTY.md](./THIRD-PARTY.md) lists the other software the interpreter
carries. The scripts, project files and tests are MIT licensed
([LICENSE-MIT](./LICENSE-MIT)).
