using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class CloudLightingSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("fd9934f0-dd98-450e-906c-334883102fcc");

	public CloudLightingSettings()
		: base("Cloud Lighting Settings", "Cloud Lighting", "Cloud color, ambient/direct-light balance, and official shadow switch.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddColourParameter("Color", "C", "clouds_color; default white.", GH_ParamAccess.item, Color.White);
		p.AddNumberParameter("Ambient Light", "A", "clouds_ambient_light; blend direct illumination with ambient, default 0.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Cast Shadows", "CS", "clouds_cast_shadows; default true.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Shadow Step Scale", "SS", "GH quality control; 1 preserves official adaptive shadow marching, higher values are faster/coarser.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("Shadow Max Steps", "SMS", "0 uses the render step limit; positive values cap cloud shadow march steps.", GH_ParamAccess.item, 0);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new CloudLightingParameter(), "Lighting", "L", "Connect to Cloud Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		Color destination = Color.White;
		double destination2 = 0.0;
		double destination3 = 1.0;
		bool destination4 = true;
		int destination5 = 0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination3) || !da.GetData(4, ref destination5))
		{
			return;
		}
		CloudLightingControls cloudLightingControls = new CloudLightingControls(new Vector4d((double)(int)destination.R / 255.0, (double)(int)destination.G / 255.0, (double)(int)destination.B / 255.0, 1.0), destination2, destination4, destination3, destination5);
		try
		{
			cloudLightingControls.Validate();
			da.SetData(0, new CloudLightingGoo(cloudLightingControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
