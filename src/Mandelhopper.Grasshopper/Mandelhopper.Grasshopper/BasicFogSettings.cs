using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class BasicFogSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("a78b010d-a14f-49b1-bdd9-a170e5b846a9");

	public BasicFogSettings()
		: base("Basic Fog Settings", "Basic Fog", "Official uniform Basic Fog settings. Connect to Fog Settings.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official basic_fog_enabled.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Visibility", "V", "Official basic_fog_visibility; default 20.", GH_ParamAccess.item, 20.0);
		p.AddColourParameter("Color", "C", "Official basic_fog_color.", GH_ParamAccess.item, Color.FromArgb(255, 231, 238, 255));
		p.AddBooleanParameter("Cast Shadows", "CS", "Official basic_fog_cast_shadows; default false.", GH_ParamAccess.item, @default: false);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new BasicFogParameter(), "Basic Fog", "B", "Connect to Fog Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		double destination3 = 20.0;
		Color destination4 = Color.FromArgb(255, 231, 238, 255);
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination2))
		{
			return;
		}
		BasicFogControls basicFogControls = new BasicFogControls(destination, destination3, new Vector4d((double)(int)destination4.R / 255.0, (double)(int)destination4.G / 255.0, (double)(int)destination4.B / 255.0, 1.0), destination2);
		try
		{
			basicFogControls.Validate();
			da.SetData(0, new BasicFogGoo(basicFogControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
