using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class IterationFogSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("ba53fc8c-082f-4fcb-825c-d7a7d4e7fbb5");

	public IterationFogSettings()
		: base("Iteration Fog Settings", "Iteration Fog", "Official iteration-count fog settings. Connect to Fog Settings.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official iteration_fog_enable.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Opacity", "O", "Official iteration_fog_opacity; default 1000.", GH_ParamAccess.item, 1000.0);
		p.AddNumberParameter("Trim", "T", "Lower iteration trim; default 4.", GH_ParamAccess.item, 4.0);
		p.AddNumberParameter("Trim High", "TH", "Upper iteration trim; default 250.", GH_ParamAccess.item, 250.0);
		p.AddNumberParameter("Color 1 Max Iter", "I1", "First colour threshold; default 8. May be below or equal to Trim; equal uses the official positive-opacity endpoint.", GH_ParamAccess.item, 8.0);
		p.AddNumberParameter("Color 2 Max Iter", "I2", "Second colour threshold; default 12. May be below I1. Equal I1 is supported only at or below Trim; otherwise the official color is undefined.", GH_ParamAccess.item, 12.0);
		p.AddColourParameter("Color 1", "C1", "Official iteration fog colour 1.", GH_ParamAccess.item, Color.White);
		p.AddColourParameter("Color 2", "C2", "Official iteration fog colour 2.", GH_ParamAccess.item, Color.White);
		p.AddColourParameter("Color 3", "C3", "Official iteration fog colour 3.", GH_ParamAccess.item, Color.White);
		p.AddNumberParameter("Brightness Boost", "BB", "Official iteration_fog_brightness_boost, range 0–1e6, default 1.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Cast Shadows", "CS", "Official iteration_fog_shadows; default true.", GH_ParamAccess.item, @default: true);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new IterationFogParameter(), "Iteration Fog", "I", "Connect to Fog Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		double destination2 = 1000.0;
		double destination3 = 4.0;
		double destination4 = 250.0;
		double destination5 = 8.0;
		double destination6 = 12.0;
		double destination7 = 1.0;
		bool destination8 = true;
		Color destination9 = Color.White;
		Color destination10 = Color.White;
		Color destination11 = Color.White;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4) || !da.GetData(4, ref destination5) || !da.GetData(5, ref destination6) || !da.GetData(6, ref destination9) || !da.GetData(7, ref destination10) || !da.GetData(8, ref destination11) || !da.GetData(9, ref destination7) || !da.GetData(10, ref destination8))
		{
			return;
		}
		IterationFogControls iterationFogControls = new IterationFogControls(destination, destination2, destination3, destination4, destination5, destination6, C(destination9), C(destination10), C(destination11), destination7, destination8);
		try
		{
			iterationFogControls.Validate();
			da.SetData(0, new IterationFogGoo(iterationFogControls));
		}
		catch (Exception ex)
		{
			da.SetDataTree(0, new global::Grasshopper.Kernel.Data.GH_Structure<IterationFogGoo>());
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
		static Vector4d C(Color c)
		{
			return new Vector4d((double)(int)c.R / 255.0, (double)(int)c.G / 255.0, (double)(int)c.B / 255.0, 1.0);
		}
	}

 

 
}
