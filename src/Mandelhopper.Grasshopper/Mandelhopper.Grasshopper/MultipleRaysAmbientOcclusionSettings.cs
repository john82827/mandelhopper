using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class MultipleRaysAmbientOcclusionSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("c53e860f-6fab-4c05-808e-b109c9811112");// 0.3.77-beta.12 新版面（單一旋轉角度）

	public MultipleRaysAmbientOcclusionSettings()
		: base("Multiple Rays Ambient Occlusion Settings", "Multiple Rays AO", "Official light-map Multiple Rays ambient occlusion.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official ambient_occlusion_enabled; default false.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Intensity", "I", "Official ambient_occlusion; default 1.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("Quality", "Q", "Official quality 1–10.", GH_ParamAccess.item, 4);
		p.AddColourParameter("Color", "C", "Official AO color.", GH_ParamAccess.item, Color.White);
		p.AddNumberParameter("Light Map Rotation", "R", "Official ao_light_map_rotation in degrees (one angle, as in the official program).", GH_ParamAccess.item, 0.0);
		p.AddTextParameter("Light Map Path", "P", "Empty uses official lightmap.jpg; connect File Path to replace it.", GH_ParamAccess.item, "");
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new AmbientOcclusionParameter(), "Ambient Occlusion", "AO", "Connect directly to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		double destination2 = 1.0;
		int destination3 = 4;
		Color destination4 = Color.White;
		double destination5 = 0.0;
		string destination6 = "";
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4) || !da.GetData(4, ref destination5) || !PathInput.Get(this, da, 5, ref destination6))
		{
			return;
		}
		AmbientOcclusionControls ambientOcclusionControls = new AmbientOcclusionControls(destination, AmbientOcclusionMode.MultipleRays, destination2, destination3, 1.0, new Vector4d((double)(int)destination4.R / 255.0, (double)(int)destination4.G / 255.0, (double)(int)destination4.B / 255.0, 1.0), new Vector4d(0.0, 0.0, destination5), destination6.Trim());
		try
		{
			ambientOcclusionControls.Validate();
			da.SetData(0, new AmbientOcclusionGoo(ambientOcclusionControls));
		}
		catch (ArgumentException ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
