using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class GlowSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("21d3558c-ff18-4a17-a3a3-99e0c072021c");

	public GlowSettings()
		: base("Glow Settings", "Glow", "Official glow intensity and two-colour interpolation. Connect to Render Effects.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official glow_enabled.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Intensity", "I", "Official glow_intensity; default 0.2.", GH_ParamAccess.item, 0.2);
		p.AddColourParameter("Color 1", "C1", "Official glow_color_1.", GH_ParamAccess.item, Color.FromArgb(159, 173, 192));
		p.AddColourParameter("Color 2", "C2", "Official glow_color_2.", GH_ParamAccess.item, Color.FromArgb(222, 236, 242));
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new GlowParameter(), "Glow", "G", "Connect to Render Effects Glow input.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = true;
		double destination2 = 0.2;
		Color destination3 = Color.FromArgb(159, 173, 192);
		Color destination4 = Color.FromArgb(222, 236, 242);
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4))
		{
			return;
		}
		GlowControls glowControls = new GlowControls(destination, destination2, new Vector4d((double)(int)destination3.R / 255.0, (double)(int)destination3.G / 255.0, (double)(int)destination3.B / 255.0, 1.0), new Vector4d((double)(int)destination4.R / 255.0, (double)(int)destination4.G / 255.0, (double)(int)destination4.B / 255.0, 1.0));
		try
		{
			glowControls.Validate();
			da.SetData(0, new GlowGoo(glowControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
