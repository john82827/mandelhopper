using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class CloudFieldSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("fa28a2e2-2ac5-40b8-b90d-4f26590e3ae2");

	public CloudFieldSettings()
		: base("Cloud Field Settings", "Cloud Field", "Official seeded Perlin cloud density, opacity and motion.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "clouds_enable; default false.", GH_ParamAccess.item, @default: false);
		p.AddIntegerParameter("Noise Iterations", "N", "clouds_noise_iterations; default 5.", GH_ParamAccess.item, 5);
		p.AddIntegerParameter("Random Seed", "S", "clouds_random_seed; default 12345.", GH_ParamAccess.item, 12345);
		p.AddNumberParameter("Opacity", "O", "clouds_opacity; default 10.", GH_ParamAccess.item, 10.0);
		p.AddNumberParameter("Density", "D", "clouds_density; default .25.", GH_ParamAccess.item, 0.25);
		p.AddNumberParameter("Period", "P", "clouds_period; default 1.", GH_ParamAccess.item, 1.0);
		p.AddVectorParameter("Speed", "V", "clouds_speed, multiplied by Frame.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddIntegerParameter("Frame", "F", "Explicit animation frame index; official frameNo.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Sharp Edges", "SE", "clouds_sharp_edges.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Sharpness", "SH", "clouds_sharpness; default 100.", GH_ParamAccess.item, 100.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new CloudFieldParameter(), "Field", "F", "Connect to Cloud Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		int destination3 = 5;
		int destination4 = 12345;
		int destination5 = 0;
		double destination6 = 10.0;
		double destination7 = 0.25;
		double destination8 = 1.0;
		double destination9 = 100.0;
		Vector3d destination10 = Vector3d.Zero;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination6) || !da.GetData(4, ref destination7) || !da.GetData(5, ref destination8) || !da.GetData(6, ref destination10) || !da.GetData(7, ref destination5) || !da.GetData(8, ref destination2) || !da.GetData(9, ref destination9))
		{
			return;
		}
		CloudFieldControls cloudFieldControls = new CloudFieldControls(destination, destination3, destination4, destination6, destination7, destination8, new Vector4d(destination10.X, destination10.Y, destination10.Z), destination5, destination2, destination9);
		try
		{
			cloudFieldControls.Validate();
			da.SetData(0, new CloudFieldGoo(cloudFieldControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
