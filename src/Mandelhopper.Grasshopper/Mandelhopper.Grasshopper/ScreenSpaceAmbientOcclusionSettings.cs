using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ScreenSpaceAmbientOcclusionSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("162a470b-6d88-4e62-921c-2335d95f7ff2");

	public ScreenSpaceAmbientOcclusionSettings()
		: base("Screen Space Ambient Occlusion Settings", "Screen Space AO", "Official depth-buffer Screen Space ambient occlusion OpenCL pass.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official ambient_occlusion_enabled; default false.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Intensity", "I", "Official ambient_occlusion; default 1.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("Quality", "Q", "Official quality 1–10; internal angular/radial count is Q squared, minimum 3.", GH_ParamAccess.item, 4);
		p.AddColourParameter("Color", "C", "Official AO color.", GH_ParamAccess.item, Color.White);
		p.AddBooleanParameter("Random", "R", "Official SSAO_random_mode; randomizes ray angle and radial step.", GH_ParamAccess.item, @default: false);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new AmbientOcclusionParameter(), "Ambient Occlusion", "AO", "Connect directly to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		double destination3 = 1.0;
		int destination4 = 4;
		Color destination5 = Color.White;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination5) || !da.GetData(4, ref destination2))
		{
			return;
		}
		bool enabled = destination;
		double intensity = destination3;
		int quality = destination4;
		Vector4d? color = new Vector4d((double)(int)destination5.R / 255.0, (double)(int)destination5.G / 255.0, (double)(int)destination5.B / 255.0, 1.0);
		bool screenSpaceRandom = destination2;
		AmbientOcclusionControls ambientOcclusionControls = new AmbientOcclusionControls(enabled, AmbientOcclusionMode.ScreenSpace, intensity, quality, 1.0, color, null, "", screenSpaceRandom);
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
