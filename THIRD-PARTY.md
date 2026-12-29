# Third-party software

What this repository and the `PythonWasm2Cs` assembly built from it carry,
under which license, and where the source is.

| Part | What it is | License |
|---|---|---|
| `src/PythonWasm2Cs/Generated` | the CPython interpreter, translated into C# | [LICENSE](LICENSE), with the notices below |
| `src/PythonWasm2Cs/stdlib.zip` | a subset of the CPython standard library | [LICENSE](LICENSE) |
| the scripts, project files, tests and `PythonStdlib.cs` | written for this repository | MIT ([LICENSE-MIT](LICENSE-MIT)) |

The `PythonWasm2Cs` assembly has the first two inside it: the translated
interpreter as its code, the archive as a resource. So does every program
that references it.

## CPython

[CPython](https://github.com/python/cpython) 3.14.6 (tag `v3.14.6`,
commit `c63aec69bd59c55314c06c23f4c22c03de76fe45`), Copyright (c)
2001-present Python Software Foundation; All Rights Reserved. License:
the Python Software Foundation License Agreement and the earlier
agreements it carries, in [LICENSE](LICENSE).

Summary of the changes made to Python, as section 3 of that agreement
asks for:

- It is built for `wasm32-wasip1` with every extension module linked
  statically, by [python-wasm](https://github.com/goccy/python-wasm)
  `v0.3.0` (commit `f6b10c6adc09e4334f748147a54be46bbddbea4a`).
- python-wasm applies three source patches (its `patches/` directory):
  `posixmodule.c` keeps its `posix_spawn` helpers without `execv`,
  `subprocess.py` uses `posix_spawn` on WASI, and `socketmodule.c` builds
  `socket.getnameinfo` without `gethostbyname`.
- python-wasm links the interpreter with an embedding API of its own
  (`py.cc`, `py.h`) and the bridge that wasmify generates for it; the
  result is `python.wasm` (SHA-256
  `ddfccaf4aa5339d2cc09a3e9f0eb15dc3499f9561ab7285239a3ca66f084946b`).
- [wasm2cs](https://github.com/guitarrapc/wasm2cs) translates that module
  into C# (`scripts/gen-python.sh`). The translation changes the form of
  the program, not what it does.
- `stdlib.zip` is python-wasm's `python_stdlib.zip` (SHA-256
  `da5660664fedea7d9be4e93f5476f819e3d44b7a0e4a81a822b04ac1a96862a2`):
  CPython's `Lib/` tree, with the patched `subprocess.py`, without
  `test`, `idlelib`, `tkinter`, `turtledemo`, `ensurepip`, `pydoc_data`,
  nested `test`/`tests` directories and compiled files.

CPython incorporates software of other authors under their own licenses.
Their notices are in
[licenses/cpython/license.rst](licenses/cpython/license.rst), CPython
3.14.6's `Doc/license.rst` ("Licenses and Acknowledgements for
Incorporated Software"). Of the libraries it lists, this build links
Expat 2.8.1 (`pyexpat`), libmpdec (`_decimal`) and HACL\* (`_md5`,
`_sha1`, `_sha2`, `_sha3`, `_blake2`, `_hmac`). It does not link zlib,
OpenSSL, SQLite, libffi, bzip2 or liblzma: `zlib`, `ssl`, `sqlite3`,
`ctypes`, `bz2` and `lzma` cannot be imported.

## Linked into the interpreter

`python.wasm` is one statically linked module, so the translated
interpreter also carries:

| Software | License | Text |
|---|---|---|
| [python-wasm](https://github.com/goccy/python-wasm) `v0.3.0`: the embedding API and its build | MIT, Copyright (c) 2026 Masaaki Goshima | [licenses/python-wasm/LICENSE](licenses/python-wasm/LICENSE) |
| [wasmify](https://github.com/goccy/wasmify) `v0.6.17`: the generated bridge and the C library additions it links (sockets, subprocess) | MIT, Copyright (c) 2026 Masaaki Goshima | [licenses/wasmify/LICENSE](licenses/wasmify/LICENSE) |
| [wasi-libc](https://github.com/WebAssembly/wasi-libc), the C library of wasi-sdk 31 | Apache-2.0 WITH LLVM-exception, Apache-2.0 or MIT; parts under their own licenses (dlmalloc CC0, cloudlibc BSD-2-Clause, musl MIT) | [licenses/wasi-libc](licenses/wasi-libc), [licenses/musl/COPYRIGHT](licenses/musl/COPYRIGHT) |
| LLVM's libc++, libc++abi and compiler-rt, of wasi-sdk 31 (Clang 22.1.0) | Apache-2.0 WITH LLVM-exception | [licenses/llvm/LICENSE.TXT](licenses/llvm/LICENSE.TXT) |

The versions are those python-wasm `v0.3.0` names: its build runs in the
image `ghcr.io/goccy/wasmify:v0.6.17`, whose Dockerfile installs wasi-sdk
31.0. The license texts of wasi-libc and musl are from wasi-libc's
`wasi-sdk-31` tag, LLVM's from `llvmorg-22.1.0` (`libcxx/LICENSE.TXT`).

## Source

- CPython: <https://github.com/python/cpython/tree/v3.14.6>.
- python-wasm, with its patches, embedding API and build:
  <https://github.com/goccy/python-wasm/tree/v0.3.0>. Its release
  `v0.3.0` has `python.wasm` and `python_stdlib.zip`, with build
  provenance that `scripts/verify-attestation.sh` checks.
- wasm2cs: the `external/wasm2cs` submodule, at the tag this repository
  pins.

## wasm2cs

[wasm2cs](https://github.com/guitarrapc/wasm2cs) (MIT) is a submodule.
Its `Wasm2Cs.Runtime` and `Wasm2Cs.Wasi` assemblies are what the
translated interpreter runs on, and are in every build's output next to
it.

This file describes what is carried and is not legal advice; the license
texts govern.
