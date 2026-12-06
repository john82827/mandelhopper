using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ChromaticAberrationSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("055649d7-aa21-43f8-9c19-0055e9c9265b");

	public ChromaticAberrationSettings()
		: base("Chromatic Aberration Settings", "Chromatic", "Official radial RGB chromatic-aberration post filter. Connect to Render Effects.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official chromatic_aberration_enabled.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Radius", "R", "Official blur radius; 0–1000, default 5.", GH_ParamAccess.item, 5.0);
		p.AddNumberParameter("Intensity", "I", "Official aberration intensity; 0–1000, default 5.", GH_ParamAccess.item, 5.0);
		p.AddBooleanParameter("Reverse", "Rev", "Reverse the official red/blue radial separation.", GH_ParamAccess.item, @default: false);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ChromaticAberrationParameter(), "Chromatic Aberration", "C", "Connect to Render Effects Chromatic Aberration input.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		double destination3 = 5.0;
		double destination4 = 5.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination2))
		{
			return;
		}
		ChromaticAberrationControls chromaticAberrationControls = new ChromaticAberrationControls(destination, destination3, destination4, destination2);
		try
		{
			chromaticAberrationControls.Validate();
			da.SetData(0, new ChromaticAberrationGoo(chromaticAberrationControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
