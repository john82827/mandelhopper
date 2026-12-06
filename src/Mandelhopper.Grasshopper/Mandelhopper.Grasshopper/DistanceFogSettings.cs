using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class DistanceFogSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("035d824f-6d67-45fd-a117-36464fb2fb86");

	public DistanceFogSettings()
		: base("Distance Fog Settings", "Distance Fog", "Official distance-from-surface volumetric fog settings. Connect to Fog Settings.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official volumetric_fog_enabled.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Density", "D", "Official default 0.5.", GH_ParamAccess.item, 0.5);
		p.AddColourParameter("Color 1", "C1", "Near-surface fog colour.", GH_ParamAccess.item, Color.FromArgb(255, 117, 117, 117));
		p.AddColourParameter("Color 2", "C2", "Middle fog colour.", GH_ParamAccess.item, Color.FromArgb(255, 0, 117, 255));
		p.AddColourParameter("Color 3", "C3", "Far fog colour.", GH_ParamAccess.item, Color.White);
		p.AddNumberParameter("Color 1 Distance", "D1", "Official default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Color 2 Distance", "D2", "Official default 2.", GH_ParamAccess.item, 2.0);
		p.AddNumberParameter("Distance Factor", "DF", "Official default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Distance From Surface", "DS", "Official default 1e-15.", GH_ParamAccess.item, 1E-15);
		p.AddBooleanParameter("Cast Shadows", "CS", "Official distance_fog_shadows; default false.", GH_ParamAccess.item, @default: false);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new DistanceFogParameter(), "Distance Fog", "D", "Connect to Fog Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		double destination2 = 0.5;
		double destination3 = 1.0;
		double destination4 = 2.0;
		double destination5 = 1.0;
		double destination6 = 1E-15;
		bool destination7 = false;
		Color destination8 = Color.FromArgb(117, 117, 117);
		Color destination9 = Color.FromArgb(0, 117, 255);
		Color destination10 = Color.White;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination8) || !da.GetData(3, ref destination9) || !da.GetData(4, ref destination10) || !da.GetData(5, ref destination3) || !da.GetData(6, ref destination4) || !da.GetData(7, ref destination5) || !da.GetData(8, ref destination6) || !da.GetData(9, ref destination7))
		{
			return;
		}
		DistanceFogControls distanceFogControls = new DistanceFogControls(destination, destination2, C(destination8), C(destination9), C(destination10), destination3, destination4, destination5, destination6, destination7);
		try
		{
			distanceFogControls.Validate();
			da.SetData(0, new DistanceFogGoo(distanceFogControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
		static Vector4d C(Color c)
		{
			return new Vector4d((double)(int)c.R / 255.0, (double)(int)c.G / 255.0, (double)(int)c.B / 255.0, 1.0);
		}
	}

 

 
}
