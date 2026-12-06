using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class MetallicSpecularSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("75fd3e8f-f69f-4ca7-b5ec-0c9d66b9c88f");

	public MetallicSpecularSettings()
		: base("Metallic Specular Settings", "Metallic Specular", "Official metallic specular settings. Connect to Material Settings.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable metallic specular.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Strength", "S", "Official metallic strength, default 2.", GH_ParamAccess.item, 2.0);
		p.AddNumberParameter("Width", "W", "Official metallic width, default 1.", GH_ParamAccess.item, 1.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new MetallicSpecularParameter(), "Metallic Specular", "M", "Connect to Material Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = true;
		double destination2 = 2.0;
		double destination3 = 1.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3))
		{
			return;
		}
		MetallicSpecularControls metallicSpecularControls = new MetallicSpecularControls(destination, destination2, destination3);
		try
		{
			metallicSpecularControls.Validate();
			da.SetData(0, new MetallicSpecularGoo(metallicSpecularControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
