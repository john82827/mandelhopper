using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class BackgroundSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	private static readonly (string Name, int Value)[] Mappings = new(string, int)[3]
	{
		("Equirectangular", 0),
		("Double Hemisphere", 1),
		("Flat", 2)
	};

	public override Guid ComponentGuid => new Guid("1de39f6d-c1f9-47bb-8c76-aa250a426183");

	public BackgroundSettings()
		: base("Background Settings", "Background", "Official procedural background and default texture mapping controls.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Three Colors", "3C", "Official background_3_colors_enable; used when Textured is false.", GH_ParamAccess.item, @default: true);
		p.AddColourParameter("Color 1", "C1", "Official upper background color.", GH_ParamAccess.item, Color.FromArgb(0, 149, 255));
		p.AddColourParameter("Color 2", "C2", "Official horizon background color.", GH_ParamAccess.item, Color.White);
		p.AddColourParameter("Color 3", "C3", "Official lower background color.", GH_ParamAccess.item, Color.FromArgb(0, 38, 1));
		p.AddNumberParameter("Brightness", "B", "Official background_brightness, range 0–1000, default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Gamma", "G", "Official background_gamma, range greater than 0–1000, default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Viewport Alpha", "A", "Rhino compositor alpha, 0 transparent to 1 opaque.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Textured", "T", "Official textured_background. Uses Mandelbulber 2.34's default background.jpg in this batch.", GH_ParamAccess.item, @default: false);
		p.AddIntegerParameter("Mapping", "M", "Official Equirectangular, Double Hemisphere, or Flat map type. Connect a Value List to populate names.", GH_ParamAccess.item, 0);
		p.AddVectorParameter("Rotation", "R", "Official background_rotation XYZ in degrees.", GH_ParamAccess.item, new Vector3d(0.0, 0.0, 0.0));
		p.AddNumberParameter("Horizontal Scale", "HS", "Official background_h_scale, 0.001–1000, default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Vertical Scale", "VS", "Official background_v_scale, 0.001–1000, default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Offset X", "OX", "Official background_texture_offset_x, -1000–1000.", GH_ParamAccess.item, 0.0);
		p.AddNumberParameter("Offset Y", "OY", "Official background_texture_offset_y, -1000–1000.", GH_ParamAccess.item, 0.0);
		p.AddTextParameter("Texture Path", "P", "Optional image path (absolute, or relative to the .gh file or the package Examples/OfficialKernel folders). Empty uses Mandelbulber 2.34's official default background.jpg. Connect a Grasshopper File Path component to replace it.", GH_ParamAccess.item, "");
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new BackgroundParameter(), "Background", "B", "Official background settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[8], Mappings);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Could not populate Mapping Value List: " + ex.Message);
		}
		bool destination = true;
		bool destination2 = false;
		Color destination3 = Color.FromArgb(0, 149, 255);
		Color destination4 = Color.White;
		Color destination5 = Color.FromArgb(0, 38, 1);
		double destination6 = 1.0;
		double destination7 = 1.0;
		double destination8 = 1.0;
		double destination9 = 1.0;
		double destination10 = 1.0;
		double destination11 = 0.0;
		double destination12 = 0.0;
		int destination13 = 0;
		string destination14 = "";
		Vector3d destination15 = new Vector3d(0.0, 0.0, 0.0);
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination5) || !da.GetData(4, ref destination6) || !da.GetData(5, ref destination7) || !da.GetData(6, ref destination8) || !da.GetData(7, ref destination2) || !da.GetData(8, ref destination13) || !da.GetData(9, ref destination15) || !da.GetData(10, ref destination9) || !da.GetData(11, ref destination10) || !da.GetData(12, ref destination11) || !da.GetData(13, ref destination12) || !PathInput.Get(this, da, 14, ref destination14))
		{
			return;
		}
		BackgroundControls backgroundControls = new BackgroundControls(destination, C(destination3), C(destination4), C(destination5), destination6, destination7, destination8, destination2, (BackgroundMapping)destination13, new Vector4d(destination15.X, destination15.Y, destination15.Z), destination9, destination10, destination11, destination12, destination14.Trim());
		try
		{
			backgroundControls.Validate();
			da.SetData(0, new BackgroundGoo(backgroundControls));
		}
		catch (Exception ex2)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex2.Message);
		}
		static Vector4d C(Color x)
		{
			return new Vector4d((double)(int)x.R / 255.0, (double)(int)x.G / 255.0, (double)(int)x.B / 255.0, 1.0);
		}
	}

 

 
}
