# Mandelhopper

**GPU fractals in Grasshopper for Rhino 8** – a port of the open-source fractal renderer [Mandelbulber 2](https://github.com/buddhi1980/mandelbulber2), version 2.34.

在 Rhino 8 的 Grasshopper 中以 GPU 生成碎形，移植自開源碎形軟體 Mandelbulber 2（2.34 版）。[中文說明在下方](#中文說明)。

![Menger sponge over a fractal landscape](docs/images/hero.jpg)

Scenes are rendered by the **unmodified Mandelbulber 2.34 OpenCL kernel**, so results match the original program, while every formula, material, light and render setting becomes a Grasshopper component or input.

- **Install:** Rhino 8 → `PackageManager` → search **mandelhopper** → Install. Also on [Food4Rhino](https://www.food4rhino.com/).
- **Download:** [Releases](../../releases) (Yak package and the complete corresponding source code).
- **Support:** [Issues](../../issues).

## Features

**From Mandelbulber 2.34**

- **438 formula and transform components** – one for every Mandelbulber 2.34 formula, with inputs grouped like the original interface.
- **Nine-slot hybrids**, exactly like Mandelbulber's hybrid mode; 14 ready-made, editable Clusters.
- **Live preview in the Rhino viewport**, following the Rhino camera.
- All original render settings as Grasshopper inputs: materials, textures, extra coloring, lights, ambient occlusion, global illumination, fog and clouds, reflections and transparency, depth of field, glow, HDR blur, image adjustments.
- **Captures:** single images, large tiled images, batches, 360° equirectangular and fisheye panoramas, stereo, animations, and the original **Nebula** (orbit density) renderer.
- The **742 Mandelbulber example scenes** are included.

![Nebula example](docs/images/nebula.jpg)

**Added in the Grasshopper port**

- **.fract ↔ Grasshopper** – load `.fract` scenes, edit them as components and write them back. *Fract → GH* turns a `.fract` file (including the bundled examples) into an editable Grasshopper definition built from Mandelhopper components and native sliders, toggles and value lists. *Fract Example Catalog* browses the examples.
- **Native Grasshopper transforms** – *Field Transform* accepts Grasshopper's Move, Rotate, Scale and Orient transforms; *Field Place* places a fractal on any Plane; lists follow normal data matching.
- **Scene composition** – *Boolean Field*, *Primitive Field*, *Field Join* and *Field Repeat* combine fractals and analytic primitives into one scene.
- **Rhino views and cameras** – Rhino 8 *Model View* / named views as capture cameras, cameras from Grasshopper points or orbits, *Viewport Sync*, and optional depth composition with Rhino geometry.
- **Geometry back to Rhino** – isosurface meshes, section contour polylines and voxel stacks from the distance field; colored point clouds and visible-surface meshes from captures; surface sampling and measuring in model units.
- **Animation with Grasshopper** – keyframe any numeric input and render sequences that resume after interruption.
- **Data and presets** – render data bundles and multi-layer EXR (depth, normals, world position); portable preset libraries.
- **GPU control** – automatic GPU choice (discrete first, then integrated) and a *GPU Load* limit that keeps the desktop responsive.
- Relative paths, status outputs that show the GPU and output folder before rendering, and messages in English and Traditional Chinese.

| `.fract` example converted to Grasshopper | One fractal placed with Grasshopper transforms |
|---|---|
| ![GeneralizedFoldBox02](docs/images/fract-to-gh.jpg) | ![Placed copies](docs/images/transforms.jpg) |

![Tools, Clusters and Render components](docs/images/components-tools-render.jpg)

## Requirements

- Rhino 8 for Windows (Grasshopper 1).
- A GPU with OpenCL 1.2 and an up-to-date driver; a discrete NVIDIA or AMD GPU is recommended. There is no CPU rendering.
- The first render of a new scene compiles the OpenCL kernel (seconds to a few minutes); compiled kernels are cached in `%LOCALAPPDATA%\Mandelhopper`.

## Getting started

After installing from the Package Manager, the files are in
`%APPDATA%\McNeel\Rhinoceros\packages\8.0\mandelhopper\1.0.0\`
(paste the path into the File Explorer address bar).

1. Open `Examples\Mandelhopper Example.3dm` in Rhino, then `Examples\Mandelhopper Example.gh` in Grasshopper.
2. Use *Save As* to keep your changes in a folder of your own – the package folder is replaced on update.
3. Relative output paths save next to your saved `.gh` file, or in `Documents\Mandelhopper` while the file is unsaved. Each capture component shows the full output path in its Status.

## Building from source

Requirements: .NET 8 SDK, Rhino 8 (`Grasshopper.dll`, `GH_IO.dll`, `RhinoCommon.dll` from `C:\Program Files\Rhino 8\`), and for the native DLLs MSYS2 UCRT64 with GCC 16 and `mingw-w64-ucrt-x86_64-qt6-static`.

```powershell
git clone --recurse-submodules https://github.com/john82827/mandelhopper.git
cd mandelhopper
dotnet restore src/Mandelhopper.Grasshopper/Mandelhopper.Grasshopper.csproj
pwsh tools/Build-OfficialCore.ps1
pwsh tools/Build-OfficialKernel.ps1
dotnet build src/Mandelhopper.Grasshopper/Mandelhopper.Grasshopper.csproj -c Release
dotnet build src/Mandelhopper.Orbit.Grasshopper/Mandelhopper.Orbit.Grasshopper.csproj -c Release
```

`vendor/mandelbulber2` is a submodule pinned to Mandelbulber 2.34, commit `109fd69ae62f81ef199575d201a7f381fa5a5744` (`UPSTREAM.lock.json`); the upstream sources are used unmodified. The same sources are also attached to each release as `mandelbulber2-2.34-109fd69-source.zip`.

| Path | Content |
|---|---|
| `src/` | C# projects (`Mandelhopper.Orbit`, `Mandelhopper.OfficialCore`, `Mandelhopper.Core`, `Mandelhopper.Backends.OpenCl`, `Mandelhopper.Grasshopper`, `Mandelhopper.Orbit.Grasshopper`) and the native hosts. |
| `tools/` | Build and packaging scripts, `GhFileUpgrade` (example file tools), icons. |
| `tests/` | Console test hosts. |
| `vendor/mandelbulber2` | Mandelbulber 2.34 (submodule). |

Code comments and development notes are mostly in Traditional Chinese.

## License and credits

Mandelhopper is free software under the **GNU General Public License v3.0 or later** (`LICENSE`).

- **Mandelbulber 2** – © Krzysztof Marczak and the Mandelbulber contributors, GPL-3.0. Its host code, OpenCL kernels and default textures are used unmodified.
- **Example scenes** – by Graeme McLaren, Krzysztof Marczak, Robert Pancoast, Sebastian Jennen and gannjondal, CC-BY 4.0.
- Statically linked libraries and their licenses: `THIRD_PARTY_NOTICES.md`.

Mandelhopper is an independent port and is not affiliated with the Mandelbulber project.

---

## 中文說明

Mandelhopper 把 Mandelbulber 2.34 的碎形公式、場景與渲染搬進 Grasshopper：以未修改的原版 OpenCL kernel 在 Rhino 視窗預覽與出圖，結果與原版一致；每個公式、材質、光源與渲染設定都是 GH 元件或輸入。

- **安裝**：Rhino 8 → `PackageManager` → 搜尋 **mandelhopper** → 安裝。
- **需求**：Rhino 8 Windows；支援 OpenCL 1.2 的顯示卡（建議 NVIDIA 或 AMD 獨立顯卡），沒有 CPU 渲染。
- **範例**：安裝後在 `%APPDATA%\McNeel\Rhinoceros\packages\8.0\mandelhopper\1.0.0\Examples\`，先開 `.3dm` 再開 `.gh`；要保留修改請另存到自己的資料夾。
- **GH 移植新增的功能**：`.fract` 自動轉成可編輯的 GH 檔；接受 GH 原生 Move／Rotate／Scale／Orient 變換與 Plane 放置；布林與多個碎形組合；Rhino 視角與 GH 點當相機；等值面網格、剖面線、點雲轉回 Rhino；GH 關鍵影格動畫；EXR 與預設庫；GPU 自動選擇與負載上限；中英雙語訊息。
- **問題回報**：請到 [Issues](../../issues)，附上 Rhino 版本、顯示卡與元件的 Status 輸出。
- **授權**：GPL-3.0-or-later；Mandelbulber 2 為 Krzysztof Marczak 與貢獻者的作品（GPL-3.0），範例場景為 CC-BY 4.0。
