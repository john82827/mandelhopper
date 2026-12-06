using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class RenderEffectsSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("f85fc097-c3e5-4599-8cf7-b4a9a4200d94");

	public RenderEffectsSettings()
		: base("Render Effects Settings", "Render Effects", "Assemble official Image Adjustments, Glow, HDR Blur and Chromatic Aberration for Preview or Capture.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddParameter(new ImageAdjustmentsParameter(), "Image Adjustments", "I", "Optional Image Adjustments Settings.", GH_ParamAccess.item);
		p[0].Optional = true;
		p.AddParameter(new GlowParameter(), "Glow", "G", "Optional Glow Settings.", GH_ParamAccess.item);
		p[1].Optional = true;
		p.AddParameter(new HdrBlurParameter(), "HDR Blur", "H", "Optional HDR Blur Settings.", GH_ParamAccess.item);
		p[2].Optional = true;
		p.AddParameter(new ChromaticAberrationParameter(), "Chromatic Aberration", "C", "Optional Chromatic Aberration Settings.", GH_ParamAccess.item);
		p[3].Optional = true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new RenderEffectsParameter(), "Effects", "E", "Connect to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		ImageAdjustmentsGoo destination = new ImageAdjustmentsGoo();
		GlowGoo destination2 = new GlowGoo();
		HdrBlurGoo destination3 = new HdrBlurGoo();
		ChromaticAberrationGoo destination4 = new ChromaticAberrationGoo();
		da.GetData(0, ref destination);
		da.GetData(1, ref destination2);
		da.GetData(2, ref destination3);
		da.GetData(3, ref destination4);
		RenderEffectsControls renderEffectsControls = new RenderEffectsControls(destination.Value, destination2.Value, destination3.Value, destination4.Value);
		try
		{
			renderEffectsControls.Validate();
			da.SetData(0, new RenderEffectsGoo(renderEffectsControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
