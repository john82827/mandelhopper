using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class CloudSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("2c0c5f4e-3675-4746-87c6-b63605f0b08d");

	public CloudSettings()
		: base("Cloud Settings", "Cloud Settings", "Assemble reusable Cloud Field, Volume and Lighting modules for Fog Settings.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddParameter(new CloudFieldParameter(), "Field", "F", "Seeded Perlin density field.", GH_ParamAccess.item);
		p[0].Optional = true;
		p.AddParameter(new CloudVolumeParameter(), "Volume", "V", "Plane/distance envelope and detail controls.", GH_ParamAccess.item);
		p[1].Optional = true;
		p.AddParameter(new CloudLightingParameter(), "Lighting", "L", "Cloud color and lighting.", GH_ParamAccess.item);
		p[2].Optional = true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new CloudsParameter(), "Clouds", "C", "Connect to Fog Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		CloudFieldGoo destination = new CloudFieldGoo();
		CloudVolumeGoo destination2 = new CloudVolumeGoo();
		CloudLightingGoo destination3 = new CloudLightingGoo();
		da.GetData(0, ref destination);
		da.GetData(1, ref destination2);
		da.GetData(2, ref destination3);
		CloudsControls cloudsControls = new CloudsControls(destination.Value, destination2.Value, destination3.Value);
		try
		{
			cloudsControls.Validate();
			da.SetData(0, new CloudsGoo(cloudsControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
