using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class DirectionalLightSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("b9671459-7c3f-42f6-a344-87e8fa34fda6");

	public DirectionalLightSettings()
		: base("Directional Light Settings", "Directional Light", "Official light #1 directional lighting, background body and shadow controls.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enables surface illumination and the optional visible sky light body.", GH_ParamAccess.item, @default: true);
		p.AddVectorParameter("Rotation", "R", "Official light1_rotation in degrees; default (-45, 45, 0).", GH_ParamAccess.item, new Vector3d(-45.0, 45.0, 0.0));
		p.AddBooleanParameter("Relative to Camera", "RC", "Official light1_relative_position; follow the Rhino camera basis.", GH_ParamAccess.item, @default: true);
		p.AddColourParameter("Color", "C", "Official light color.", GH_ParamAccess.item, Color.White);
		p.AddNumberParameter("Intensity", "I", "Surface-light intensity and a multiplier of the visible sky body; default 1.", GH_ParamAccess.item, 1.0);
		p.AddColourParameter("Fill Light", "F", "Official global fill_light_color, default black.", GH_ParamAccess.item, Color.Black);
		p.AddNumberParameter("Visibility", "V", "Only the visible sky light body. Requires Background Viewport Alpha above 0.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Size", "S", "Only the visible sky light body's angular spread. Official default 0.5 is narrow.", GH_ParamAccess.item, 0.5);
		p.AddNumberParameter("Contour Sharpness", "CS", "Only the visible sky light body's edge falloff.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Cast Shadows", "SH", "Official light1_cast_shadows, default true.", GH_ParamAccess.item, @default: true);
		p.AddBooleanParameter("Penetrating", "P", "Official light1_penetrating, default true. Turn off for full-distance fractal self-shadows.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Soft Shadow Cone", "SC", "Official soft_shadow_cone in degrees, default 1. Zero selects hard shadow.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Shadow Distance", "SD", "Maximum surface-shadow ray distance in field/world units. Zero preserves existing full-distance or penetrating shadows. With Penetrating off, a positive value retains nearby blockers and excludes more distant layers.", GH_ParamAccess.item, 0.0);
        p.AddBooleanParameter("Volumetric","VOL","Enable independent volumetric emission from this light.",GH_ParamAccess.item,false);p.AddNumberParameter("Volumetric Visibility","VV","Volume emission strength, independent from the visible sky disc.",GH_ParamAccess.item,1);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new LightingParameter(), "Lighting", "L", "Official lighting settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = true;
		bool destination2 = true;
		bool destination3 = true;
		bool destination4 = true;
		Vector3d destination5 = new Vector3d(-45.0, 45.0, 0.0);
		Color destination6 = Color.White;
		Color destination7 = Color.Black;
		double destination8 = 1.0;
		double destination9 = 1.0;
		double destination10 = 0.5;
		double destination11 = 1.0;
		double destination12 = 1.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination5) || !da.GetData(2, ref destination2) || !da.GetData(3, ref destination6) || !da.GetData(4, ref destination8) || !da.GetData(5, ref destination7) || !da.GetData(6, ref destination9) || !da.GetData(7, ref destination10) || !da.GetData(8, ref destination11) || !da.GetData(9, ref destination3) || !da.GetData(10, ref destination4) || !da.GetData(11, ref destination12))
		{
			return;
		}
		double shadowDistance = 0.0;
		if (Params.Input.Count > 12) da.GetData(12, ref shadowDistance);
		LightingControls lightingControls = new LightingControls(destination, new Vector4d(destination5.X, destination5.Y, destination5.Z), destination2, C(destination6), destination8, C(destination7), destination9, destination10, destination11, destination3, destination4, destination12, shadowDistance);
		try
		{
			bool vol=false;double vv=1;if(Params.Input.Count>13)da.GetData(13,ref vol);if(Params.Input.Count>14)da.GetData(14,ref vv);lightingControls=lightingControls with{Volumetric=vol,VolumetricVisibility=vv};
            lightingControls.Validate();
			da.SetData(0, new LightingGoo(lightingControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
		static Vector4d C(Color x)
		{
			return new Vector4d((double)(int)x.R / 255.0, (double)(int)x.G / 255.0, (double)(int)x.B / 255.0, 1.0);
		}
	}

 

 
}
