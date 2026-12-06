// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Backends.OpenCl;

namespace Mandelhopper.Grasshopper;

/// <summary>
/// 1.0.0：GPU 負載上限（這個 Rhino 工作階段的所有 Preview／Capture／Batch／Nebula 渲染共用）。沒有放這個元件時為 Auto：
/// 內顯自動 Balanced，避免整台電腦卡頓；獨立顯卡 Full，效能與圖像與先前相同。節流只在派送之間閒置，圖像不變。
/// GPU load limit shared by every render in this Rhino session. Without this component the mode is Auto.
/// </summary>
public sealed class GpuLoadComponent : MandelhopperComponent
{
	static readonly (string Name, int Value)[] Choices =
	{
		("Auto (integrated GPU: Balanced, discrete GPU: Full)", (int)GpuLoad.Auto),
		("Full", (int)GpuLoad.Full),
		("Balanced", (int)GpuLoad.Balanced),
		("Light", (int)GpuLoad.Light),
	};

	public GpuLoadComponent()
		: base("GPU Load", "GPU Load", "GPU load limit for all Mandelhopper renders in this Rhino session. Auto = Balanced on integrated GPUs (keeps the desktop responsive), Full on discrete GPUs. Throttling only idles between GPU dispatches, so images are unchanged; renders just take longer.", "Mandelhopper", "05 Render")
	{
	}

	public override Guid ComponentGuid => new Guid("29153c6c-2b30-40d1-86b1-991997d2cf85");

	public override GH_Exposure Exposure => GH_Exposure.primary;

	protected override System.Drawing.Bitmap? Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForKey("Mandelhopper/05 Render|OpenCL Devices");

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddIntegerParameter("Load", "L", "0 Auto, 1 Full (no limit), 2 Balanced (about 2/3 GPU time), 3 Light (about 1/3 GPU time).", GH_ParamAccess.item, 0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddTextParameter("Status", "S", "Mode applied to each OpenCL GPU.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		EnumValueListBinder.Populate(Params.Input[0], Choices);
		int value = 0;
		if (!da.GetData(0, ref value)) return;
		if (value < 0 || value > 3)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "⟦Load must be 0 (Auto), 1 (Full), 2 (Balanced) or 3 (Light).‖Load 必須是 0（Auto）、1（Full）、2（Balanced）或 3（Light）。⟧");
			return;
		}
		GpuLoadSetting.Current = (GpuLoad)value;
		string devices;
		try
		{
			devices = string.Join("\n", OpenClMandelbulb.EnumerateGpuDevices().Select((d, i) => $"{i}: {d.Name} ({d.KindLabel}) → {GpuLoadSetting.Label(GpuLoadSetting.Effective(d))}"));
		}
		catch (Exception ex)
		{
			devices = ex.Message;
		}
		da.SetData(0, Mandelhopper.Core.Bilingual.T("GPU load", "GPU 負載") + ": " + (GpuLoad)value + "\n" + devices);
	}

	public override void RemovedFromDocument(GH_Document document)
	{
		GpuLoadSetting.Current = GpuLoad.Auto;
		base.RemovedFromDocument(document);
	}

	public override void DocumentContextChanged(GH_Document document, GH_DocumentContext context)
	{
		if (context == GH_DocumentContext.Close || context == GH_DocumentContext.Unloaded) GpuLoadSetting.Current = GpuLoad.Auto;
		base.DocumentContextChanged(document, context);
	}
}
