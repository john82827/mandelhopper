// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Backends.OpenCl;

namespace Mandelhopper.Grasshopper;

public sealed class OpenClDevices : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("46ab454c-d31c-48b8-8f5f-56be9f3c8d5a");

	public OpenClDevices()
		: base("OpenCL Devices", "GPU Devices", "Lists OpenCL GPUs in automatic order (discrete GPU → integrated GPU) with index, name, driver version and kind. Index 0 is what GPU = 0 uses.", "Mandelhopper", "05 Render")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Refresh", "R", "Toggle to enumerate devices again.", GH_ParamAccess.item, @default: false);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddIntegerParameter("Indices", "I", "Connect one index to Preview or Capture GPU.", GH_ParamAccess.list);
		p.AddTextParameter("Names", "N", "GPU names in index order.", GH_ParamAccess.list);
		p.AddTextParameter("Drivers", "D", "OpenCL driver versions.", GH_ParamAccess.list);
		p.AddTextParameter("Kinds", "K", "Discrete GPU or Integrated GPU, in index order.", GH_ParamAccess.list);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		try
		{
			IReadOnlyList<GpuDevice> readOnlyList = OpenClMandelbulb.EnumerateGpuDevices();
			da.SetDataList(0, Enumerable.Range(0, readOnlyList.Count));
			da.SetDataList(1, readOnlyList.Select((GpuDevice d) => d.Name));
			da.SetDataList(2, readOnlyList.Select((GpuDevice d) => d.Version));
			da.SetDataList(3, readOnlyList.Select((GpuDevice d) => d.KindLabel));
			if (readOnlyList.Count == 0)
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "⟦No OpenCL GPU detected. Install or update the graphics driver.‖找不到 OpenCL GPU，請安裝或更新顯示卡驅動程式。⟧");
			}
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
