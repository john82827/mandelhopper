using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class DepthOfFieldSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("d95dbcb1-2388-4bb5-984f-86bbab169d06");

	public DepthOfFieldSettings()
		: base("Depth of Field Settings", "Depth of Field", "Official depth-aware classic DOF controls. Connect to Camera Effects.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official DOF enabled.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Focus", "F", "Neutral focus distance; default 6.", GH_ParamAccess.item, 6.0);
		p.AddNumberParameter("Radius", "R", "Blur depth multiplier; default 10.", GH_ParamAccess.item, 10.0);
		p.AddNumberParameter("Maximum Radius", "Max", "Maximum blur radius in pixels; default 250.", GH_ParamAccess.item, 250.0);
		p.AddBooleanParameter("HDR", "HDR", "Preserve values above 1 during blur.", GH_ParamAccess.item, @default: false);
		p.AddIntegerParameter("Passes", "P", "DOF passes, 1–10.", GH_ParamAccess.item, 1);
		p.AddNumberParameter("Blur Opacity", "O", "Phase-II blur opacity control, 0.01–10; default 4.", GH_ParamAccess.item, 4.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new DepthOfFieldParameter(), "Depth of Field", "DOF", "Connect to Camera Effects.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		double destination3 = 6.0;
		double destination4 = 10.0;
		double destination5 = 250.0;
		double destination6 = 4.0;
		int destination7 = 1;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination5) || !da.GetData(4, ref destination2) || !da.GetData(5, ref destination7) || !da.GetData(6, ref destination6))
		{
			return;
		}
		DepthOfFieldControls depthOfFieldControls = new DepthOfFieldControls(destination, destination3, destination4, destination5, destination2, destination7, destination6);
		try
		{
			depthOfFieldControls.Validate();
			da.SetData(0, new DepthOfFieldGoo(depthOfFieldControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
