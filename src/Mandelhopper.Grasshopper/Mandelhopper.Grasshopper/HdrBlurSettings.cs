using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class HdrBlurSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("71a061fe-74ae-4ee8-8ca0-dd7b87ed36a8");

	public HdrBlurSettings()
		: base("HDR Blur Settings", "HDR Blur", "Official HDR blur post filter. Connect to Render Effects.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official hdr_blur_enabled.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Radius", "R", "Official hdr_blur_radius; 0.0001–1000, default 10.", GH_ParamAccess.item, 10.0);
		p.AddNumberParameter("Intensity", "I", "Official hdr_blur_intensity; 0–1000, default 0.1.", GH_ParamAccess.item, 0.1);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new HdrBlurParameter(), "HDR Blur", "H", "Connect to Render Effects HDR Blur input.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		double destination2 = 10.0;
		double destination3 = 0.1;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3))
		{
			return;
		}
		HdrBlurControls hdrBlurControls = new HdrBlurControls(destination, destination2, destination3);
		try
		{
			hdrBlurControls.Validate();
			da.SetData(0, new HdrBlurGoo(hdrBlurControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
