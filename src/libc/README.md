# Third-party C headers

The files in `include/` come from the `include/` directory of the `llvm-mingw-20260616-ucrt-x86_64` distribution for Windows x86-64 with UCRT. [LLVM-MinGW release](https://github.com/mstorsjo/llvm-mingw/releases/tag/20260616)

The LLVM-MinGW build script for this release pins the MinGW-w64 component to commit `c28e9555bb8800c53449f42a465ad9a5676fce88`. [Build script](https://github.com/mstorsjo/llvm-mingw/blob/20260616/build-mingw-w64.sh) · [MinGW-w64 source at that commit](https://github.com/mingw-w64/mingw-w64/tree/c28e9555bb8800c53449f42a465ad9a5676fce88)

## Licensing

The files in `include/` are governed by their applicable upstream licenses. Distributions containing these files must include the applicable copyright notices and license texts.

Hatr's own code is licensed under the [PolyForm Strict License 1.0.0](../../LICENSE).
