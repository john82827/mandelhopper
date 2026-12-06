// SPDX-License-Identifier: GPL-3.0-or-later
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Orbit.Grasshopper;
namespace Mandelhopper.Grasshopper;

/// <summary>
/// 1.0.0：GPU 的 Value List 用固定標示，不列出實際顯卡型號（別台電腦開啟時不會先看到這台電腦的顯卡名稱，也不必等列舉完成）。
/// 0 = 自動（獨立顯卡 → 內顯）；-2／-3 = 指定獨立顯卡／內顯；實際型號看 OpenCL Devices 元件。
/// Fixed labels by device kind instead of device names: 0 = Auto, -2/-3 = discrete GPU / integrated GPU.
/// </summary>
internal static class GpuValueListBinder
{
 internal static readonly (string Name,int Value)[] Choices=
 {
  ("Auto (discrete GPU → integrated GPU)",0),
  ("Discrete GPU",Mandelhopper.Backends.OpenCl.OpenClMandelbulb.DiscreteGpuDevice),
  ("Integrated GPU",Mandelhopper.Backends.OpenCl.OpenClMandelbulb.IntegratedGpuDevice),
 };

 public static void Populate(IGH_Param gpuInput)=>Populate(gpuInput,0);

 // 也跟著 Relay 往上找（範例檔的 GPU Value List 經過 Relay 接到 Preview／Capture）。
 static void Populate(IGH_Param input,int depth)
 {
  if(input.Sources.OfType<global::Grasshopper.Kernel.Special.GH_ValueList>().Any())ValueListChoices.Populate(input,Choices,0);
  if(depth>=4)return;
  foreach(var relay in input.Sources.Where(s=>s.GetType().Name=="GH_Relay").ToArray())Populate(relay,depth+1);
 }
}
