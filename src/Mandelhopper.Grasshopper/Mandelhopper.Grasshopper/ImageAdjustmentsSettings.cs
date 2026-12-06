using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ImageAdjustmentsSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("ea15916d-602e-4072-a6c1-76ee2c7953da");

	public ImageAdjustmentsSettings()
		: base("Image Adjustments Settings", "Image Adjustments", "Official brightness, contrast, gamma, HDR tone mapping and saturation. Connect to Render Effects.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddNumberParameter("Brightness", "B", "Official brightness; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Contrast", "C", "Official contrast around 0.5; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Gamma", "G", "Official output gamma; default 1.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("HDR", "H", "Official hdr: apply tanh tone mapping before saturation and gamma.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Saturation", "S", "Official saturation; 0 is monochrome and 1 preserves colour.", GH_ParamAccess.item, 1.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ImageAdjustmentsParameter(), "Image Adjustments", "I", "Connect to Render Effects Image input.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		double destination = 1.0;
		double destination2 = 1.0;
		double destination3 = 1.0;
		double destination4 = 1.0;
		bool destination5 = false;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination5) || !da.GetData(4, ref destination4))
		{
			return;
		}
		ImageAdjustmentsControls imageAdjustmentsControls = new ImageAdjustmentsControls(destination, destination2, destination3, destination5, destination4);
		try
		{
			imageAdjustmentsControls.Validate();
			da.SetData(0, new ImageAdjustmentsGoo(imageAdjustmentsControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
