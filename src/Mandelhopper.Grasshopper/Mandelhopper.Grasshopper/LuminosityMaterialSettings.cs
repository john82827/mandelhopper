using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class LuminosityMaterialSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("1a3546dd-e1d7-4477-9198-38e9298559c0");

	public LuminosityMaterialSettings()
		: base("Luminosity Material Settings", "Luminosity", "Official luminosity with named layer inputs.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddNumberParameter("Strength", "S", "Official luminosity, default 0.", GH_ParamAccess.item, 0.0);
		p.AddColourParameter("Color", "C", "Official luminosity color.", GH_ParamAccess.item, Color.White);
		p.AddParameter(new TextureLayerParameter(), "Luminosity Texture", "LT", "Luminosity Texture Layer.", GH_ParamAccess.item);
		p[2].Optional = true;
		p.AddParameter(new PerlinLayerParameter(), "Luminosity Perlin", "LP", "Luminosity Perlin Layer.", GH_ParamAccess.item);
		p[3].Optional = true;
		p.AddParameter(new GradientLayerParameter(), "Luminosity Gradient", "LG", "Luminosity Gradient Layer.", GH_ParamAccess.item);
		p[4].Optional = true;
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new LuminosityMaterialParameter(), "Luminosity", "L", "Connect to Material Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		double destination = 0.0;
		Color destination2 = Color.White;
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
		LuminosityMaterialControls luminosityMaterialControls = new LuminosityMaterialControls(destination, new Vector4d((double)(int)destination2.R / 255.0, (double)(int)destination2.G / 255.0, (double)(int)destination2.B / 255.0, 1.0), destination3?.Value, destination4?.Value, destination5?.Value);
		try
		{
			luminosityMaterialControls.Validate();
			da.SetData(0, new LuminosityMaterialGoo(luminosityMaterialControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
