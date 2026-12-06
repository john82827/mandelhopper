using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class CloudVolumeSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	private static readonly (string, int)[] Shape = new(string, int)[2]
	{
		("Volumetric", 0),
		("Plane Layer", 1)
	};

	private static readonly (string, int)[] Placement = new(string, int)[2]
	{
		("Surface Distance", 0),
		("Distance Layer", 1)
	};

	public override Guid ComponentGuid => new Guid("0dbcb852-4fc8-4bea-9a7c-263c6c9a3509");

	public CloudVolumeSettings()
		: base("Cloud Volume Settings", "Cloud Volume", "Official plane/distance cloud envelopes and DE detail controls.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddIntegerParameter("Shape", "S", "Cloud volume shape; select from Value List.", GH_ParamAccess.item, 0);
		p.AddNumberParameter("Height", "H", "clouds_height; default 1.", GH_ParamAccess.item, 1.0);
		p.AddPointParameter("Center", "C", "clouds_center; default world origin.", GH_ParamAccess.item, Point3d.Origin);
		p.AddVectorParameter("Rotation", "R", "clouds_rotation in degrees.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddIntegerParameter("Placement", "P", "Surface Distance or Distance Layer; select from Value List.", GH_ParamAccess.item, 0);
		p.AddNumberParameter("Distance", "D", "clouds_distance; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Distance Layer", "DL", "clouds_distance_layer; default .5.", GH_ParamAccess.item, 0.5);
		p.AddNumberParameter("Detail Accuracy", "A", "clouds_detail_accuracy; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("DE Approaching", "DEA", "clouds_DE_approaching; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("DE Multiplier", "DEM", "clouds_DE_multiplier; default 1.", GH_ParamAccess.item, 1.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new CloudVolumeParameter(), "Volume", "V", "Connect to Cloud Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		int destination = 0;
		int destination2 = 0;
		double destination3 = 1.0;
		double destination4 = 1.0;
		double destination5 = 0.5;
		double destination6 = 1.0;
		double destination7 = 1.0;
		double destination8 = 1.0;
		Point3d destination9 = Point3d.Origin;
		Vector3d destination10 = Vector3d.Zero;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination9) || !da.GetData(3, ref destination10) || !da.GetData(4, ref destination2) || !da.GetData(5, ref destination4) || !da.GetData(6, ref destination5) || !da.GetData(7, ref destination6) || !da.GetData(8, ref destination7) || !da.GetData(9, ref destination8))
		{
			return;
		}
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[0], Shape);
			EnumValueListBinder.Populate(base.Params.Input[4], Placement);
			bool flag = ((destination < 0 || destination > 1) ? true : false);
			bool flag2 = flag;
			if (!flag2)
			{
				bool flag3 = ((destination2 < 0 || destination2 > 1) ? true : false);
				flag2 = flag3;
			}
			if (flag2)
			{
				throw new ArgumentException("Cloud Shape/Placement must use listed values 0 or 1.");
			}
			CloudVolumeControls cloudVolumeControls = new CloudVolumeControls(destination == 1, destination3, new Vector4d(destination9.X, destination9.Y, destination9.Z), new Vector4d(destination10.X, destination10.Y, destination10.Z), destination2 == 1, destination4, destination5, destination6, destination7, destination8);
			cloudVolumeControls.Validate();
			da.SetData(0, new CloudVolumeGoo(cloudVolumeControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
