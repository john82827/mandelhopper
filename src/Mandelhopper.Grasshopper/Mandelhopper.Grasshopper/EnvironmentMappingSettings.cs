using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class EnvironmentMappingSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("23df2f75-d2fb-4d63-890d-7844aaebf70b");

	public EnvironmentMappingSettings()
		: base("Environment Mapping Settings", "Environment Map", "Official env_mapping_enable and file_envmap. Enable it and give Material Settings a Reflectance greater than zero to show the reflection.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official env_mapping_enable, default false.", GH_ParamAccess.item, @default: false);
		p.AddTextParameter("Environment Map Path", "P", "Optional image path (absolute, or relative to the .gh file or the package Examples/OfficialKernel folders). Empty uses Mandelbulber 2.34's official default envmap.jpg. Connect a Grasshopper File Path component to replace it.", GH_ParamAccess.item, "");
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new EnvironmentParameter(), "Environment", "E", "Official environment mapping settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		string destination2 = "";
		if (!da.GetData(0, ref destination) || !PathInput.Get(this, da, 1, ref destination2))
		{
			return;
		}
		EnvironmentControls environmentControls = new EnvironmentControls(destination, destination2.Trim());
		try
		{
			environmentControls.Validate();
			da.SetData(0, new EnvironmentGoo(environmentControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
