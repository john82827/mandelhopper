using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class VolumetricScatteringSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("8952fe91-58f3-4f96-8b27-1bb2a00440af");

	public VolumetricScatteringSettings()
		: base("Volumetric Scattering Settings", "Vol Scattering", "Official Rayleigh blue and Mie red scattering for volumetric lighting and fog.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddNumberParameter("Rayleigh Blue", "RB", "rayleigh_scattering_blue; official default 0, range 0–1e15.", GH_ParamAccess.item, 0.0);
		p.AddNumberParameter("Mie Red", "MR", "rayleigh_scattering_red; official default 0, range 0–1e15.", GH_ParamAccess.item, 0.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new VolumetricScatteringParameter(), "Scattering", "S", "Connect to Fog Settings > Scattering.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		double destination = 0.0;
		double destination2 = 0.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2))
		{
			return;
		}
		VolumetricScatteringControls volumetricScatteringControls = new VolumetricScatteringControls(destination, destination2);
		try
		{
			volumetricScatteringControls.Validate();
			da.SetData(0, new VolumetricScatteringGoo(volumetricScatteringControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
