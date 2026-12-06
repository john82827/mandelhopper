using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ReflectionMaterialSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("0d65b82f-96af-4014-a18c-e7633af75191");

	public ReflectionMaterialSettings()
		: base("Reflection Material Settings", "Reflection", "Official reflection with named layer inputs.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddNumberParameter("Reflectance", "R", "Official reflectance; requires Environment Mapping.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Fresnel Reflectance", "FR", "Use Fresnel reflectance.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Index of Refraction", "IOR", "Official IOR, default 1.5.", GH_ParamAccess.item, 1.5);
		p.AddParameter(new TextureLayerParameter(), "Reflectance Texture", "RT", "Reflectance Texture Layer.", GH_ParamAccess.item);
		p[3].Optional = true;
		p.AddParameter(new PerlinLayerParameter(), "Reflectance Perlin", "RP", "Reflectance Perlin Layer.", GH_ParamAccess.item);
		p[4].Optional = true;
		p.AddParameter(new GradientLayerParameter(), "Reflectance Gradient", "RG", "Reflectance Gradient Layer.", GH_ParamAccess.item);
		p[5].Optional = true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ReflectionMaterialParameter(), "Reflection", "R", "Connect to Material Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		double destination = 0.0;
		double destination2 = 1.5;
		bool destination3 = false;
		TextureLayerGoo destination4 = null;
		PerlinLayerGoo destination5 = null;
		GradientLayerGoo destination6 = null;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination2))
		{
			return;
		}
		da.GetData(3, ref destination4);
		da.GetData(4, ref destination5);
		da.GetData(5, ref destination6);
		ReflectionMaterialControls reflectionMaterialControls = new ReflectionMaterialControls(destination, destination3, destination2, destination4?.Value, destination5?.Value, destination6?.Value);
		try
		{
			reflectionMaterialControls.Validate();
			da.SetData(0, new ReflectionMaterialGoo(reflectionMaterialControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
