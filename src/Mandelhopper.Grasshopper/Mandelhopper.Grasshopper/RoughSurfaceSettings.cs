using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class RoughSurfaceSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("d5cf38af-f78b-49ab-910a-43b55402cbc7");

	public RoughSurfaceSettings()
		: base("Rough Surface Settings", "Rough Surface", "Official roughness with named layer inputs.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official rough_surface.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Surface Roughness", "SR", "Range 0–1, default 0.01.", GH_ParamAccess.item, 0.01);
		p.AddNumberParameter("Metallic Roughness", "MR", "Default 0.1.", GH_ParamAccess.item, 0.1);
		p.AddParameter(new TextureLayerParameter(), "Roughness Texture", "RT", "Roughness Texture Layer.", GH_ParamAccess.item);
		p[3].Optional = true;
		p.AddParameter(new GradientLayerParameter(), "Roughness Gradient", "RG", "Roughness Gradient Layer.", GH_ParamAccess.item);
		p[4].Optional = true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new RoughSurfaceParameter(), "Rough Surface", "R", "Connect to Material Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		double destination2 = 0.01;
		double destination3 = 0.1;
		TextureLayerGoo destination4 = null;
		GradientLayerGoo destination5 = null;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3))
		{
			return;
		}
		da.GetData(3, ref destination4);
		da.GetData(4, ref destination5);
		RoughSurfaceControls roughSurfaceControls = new RoughSurfaceControls(destination, destination2, destination3, destination4?.Value, destination5?.Value);
		try
		{
			roughSurfaceControls.Validate();
			da.SetData(0, new RoughSurfaceGoo(roughSurfaceControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
