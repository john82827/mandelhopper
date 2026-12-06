using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class SurfaceMaterialSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("32649195-972d-4236-b23f-e6ab6abe941a");

	public SurfaceMaterialSettings()
		: base("Surface Material Settings", "Surface Material", "Official base surface color and shading with named layer inputs.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddColourParameter("Color", "C", "Official surface color.", GH_ParamAccess.item, Color.FromArgb(194, 194, 194));
		p.AddNumberParameter("Shading", "Sh", "Official shading, default 1.", GH_ParamAccess.item, 1.0);
		p.AddParameter(new TextureLayerParameter(), "Color Texture", "CT", "Color Texture Layer.", GH_ParamAccess.item);
		p[2].Optional = true;
		p.AddParameter(new PerlinLayerParameter(), "Surface Perlin", "SP", "Surface Perlin Layer.", GH_ParamAccess.item);
		p[3].Optional = true;
		p.AddParameter(new GradientLayerParameter(), "Surface Gradient", "SG", "Surface Gradient Layer.", GH_ParamAccess.item);
		p[4].Optional = true;
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new SurfaceMaterialParameter(), "Surface", "S", "Connect to Material Settings Surface input.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		Color destination = Color.FromArgb(194, 194, 194);
		double destination2 = 1.0;
		TextureLayerGoo destination3 = null;
		PerlinLayerGoo destination4 = null;
		GradientLayerGoo destination5 = null;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2))
		{
			return;
		}
		da.GetData(2, ref destination3);
		da.GetData(3, ref destination4);
		da.GetData(4, ref destination5);
		SurfaceMaterialControls surfaceMaterialControls = new SurfaceMaterialControls(new Vector4d((double)(int)destination.R / 255.0, (double)(int)destination.G / 255.0, (double)(int)destination.B / 255.0, 1.0), destination2, destination3?.Value, destination4?.Value, destination5?.Value);
		try
		{
			surfaceMaterialControls.Validate();
			da.SetData(0, new SurfaceMaterialGoo(surfaceMaterialControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
