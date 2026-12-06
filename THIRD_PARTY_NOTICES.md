# Mandelhopper 1.0.0 – Licenses and third-party notices / 授權與第三方聲明

## Mandelhopper

Mandelhopper is free software released under the **GNU General Public License, version 3 or (at your option) any later version (GPL-3.0-or-later)**. The full license text is in `LICENSE`. There is no warranty.

Mandelhopper 是自由軟體，以 **GPL-3.0-or-later** 授權發布，完整條文見 `LICENSE`，不提供任何擔保。

The complete corresponding source code of this release (Mandelhopper sources, build scripts, and the pinned Mandelbulber 2.34 sources it compiles) is available at https://github.com/john82827/mandelhopper (tag `v1.0.0`); the release page also attaches `mandelhopper-1.0.0-source.zip` and `mandelbulber2-2.34-109fd69-source.zip`.

本版的完整對應原始碼（Mandelhopper 原始碼、建置腳本，以及編譯時使用的 Mandelbulber 2.34 原始碼）公開在 https://github.com/john82827/mandelhopper（tag `v1.0.0`），Release 頁面另附 `mandelhopper-1.0.0-source.zip` 與 `mandelbulber2-2.34-109fd69-source.zip`。

## Mandelbulber 2.34

- Upstream: https://github.com/buddhi1980/mandelbulber2, tag `2.34`, commit `109fd69ae62f81ef199575d201a7f381fa5a5744` (`UPSTREAM.lock.json`).
- License: GPL-3.0 (`Licenses/OfficialCore/Mandelbulber2-COPYING`). Copyright Krzysztof Marczak and the Mandelbulber contributors.
- The original host C++ code and OpenCL kernels are compiled unmodified into `Mandelhopper.OfficialKernel.Native.dll` and `Mandelhopper.OfficialCore.Native.dll`; the OpenCL sources in `OfficialKernel/` are copied unmodified. Mandelhopper adds adapters around them; the upstream author and license headers are kept.
- 原版主機端 C++ 與 OpenCL kernel 未經修改編入上述兩個原生 DLL，`OfficialKernel/` 的 OpenCL 原始碼原樣複製；Mandelhopper 只在外層加轉接，保留上游作者與授權標示。
- Textures in `OfficialKernel/textures/` are the default textures distributed with Mandelbulber 2.34.
- `OfficialKernel/textures/` 的貼圖是 Mandelbulber 2.34 隨附的預設貼圖。

## Mandelbulber example scenes / 範例場景

`Examples/fract/` contains the 742 example `.fract` files distributed with Mandelbulber 2.34. The author collections are licensed **Creative Commons Attribution 4.0 (CC-BY 4.0)** as stated in their folder names (Graeme McLaren, Krzysztof Marczak, Robert Pancoast, Sebastian Jennen, gannjondal); author credits inside the files are kept. The only change is that absolute file paths from the authors' computers were replaced by `$SHARED_DIR/...` relative paths, and `anim_keyframe_dir` lines were removed.

`Examples/fract/` 是 Mandelbulber 2.34 隨附的 742 個範例。各作者合集依資料夾名稱以 **CC-BY 4.0** 授權，檔案內的作者標示都保留。唯一的修改是把作者電腦上的絕對路徑改成 `$SHARED_DIR/...` 相對路徑，並移除 `anim_keyframe_dir` 行。

## Statically linked libraries / 靜態連結的函式庫

The native DLLs are built with MSYS2 UCRT64 GCC and link the following libraries statically. Their license texts are in `Licenses/ThirdParty/` and `Licenses/OfficialCore/`.

原生 DLL 以 MSYS2 UCRT64 GCC 建置，靜態連結以下函式庫；授權條文在 `Licenses/ThirdParty/` 與 `Licenses/OfficialCore/`。

| Library | License |
|---|---|
| Qt 6 (QtCore, QtGui) | LGPL-3.0-only / GPL-3.0 (used under GPL-3.0 together with this program) |
| GNU Scientific Library (GSL) | GPL-3.0-or-later |
| GCC runtime, libstdc++, libgomp | GPL-3.0 with GCC Runtime Library Exception 3.1 |
| mingw-w64 runtime, winpthreads | ZPL 2.1 / MIT-style (see files) |
| GLib | LGPL-2.1-or-later |
| gettext (libintl), libiconv | LGPL-2.1-or-later |
| graphite2 | LGPL-2.1-or-later / MPL-2.0 |
| HarfBuzz | MIT ("Old MIT") |
| FreeType | FreeType License (FTL) |
| libpng | libpng license |
| zlib | zlib license |
| bzip2 | bzip2 license (BSD-style) |
| Brotli | MIT |
| PCRE2 | BSD-3-Clause with PCRE2 exception |
| libb2 (BLAKE2) | CC0-1.0 |
| OpenSSL 3 | Apache-2.0 |

Because the whole program is distributed under GPL-3.0 with complete corresponding source, the LGPL relinking requirement is met by the source package.

整個程式以 GPL-3.0 發布並提供完整對應原始碼，因此 LGPL 函式庫「可重新連結」的要求由原始碼包滿足。

## Rhino and Grasshopper

Mandelhopper is a plug-in for Rhinoceros 8 / Grasshopper (Robert McNeel & Associates). Rhino, RhinoCommon and Grasshopper are proprietary and are **not** included in this package; they are system libraries of the host application that the user already has.

Mandelhopper 是 Rhino 8／Grasshopper 的外掛。Rhino、RhinoCommon 與 Grasshopper 是 McNeel 的專有軟體，**不包含**在本套件中，屬於使用者已安裝之宿主程式的系統程式庫。
