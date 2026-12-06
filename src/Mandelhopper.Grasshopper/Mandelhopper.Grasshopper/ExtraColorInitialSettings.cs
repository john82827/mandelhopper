using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorInitialSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("2b44dd57-7c5b-433c-b130-b8ee993c105a");

	public ExtraColorInitialSettings()
		: base("Extra Color Initial Condition", "Extra Initial", "Official initial color value and initial-point radius/XYZ sources.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable this initial-value and initial-condition group. When false it contributes exactly zero.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Initial Value", "V", "Official initial_color_value; default 0.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Initial Condition", "IC", "Enable initial-condition radius/XYZ sources inside this group.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Radius", "R", "Add the initial point radius. Requires Initial Condition.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Radius Weight", "RW", "Initial radius weight; default 1.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("XYZ", "XYZ", "Add weighted initial XYZ coordinates. Requires Initial Condition.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Signed XYZ", "S", "Use signed XYZ. False follows the official default and uses absolute XYZ.", GH_ParamAccess.item, @default: false);
		p.AddVectorParameter("XYZ Weights", "W", "Initial XYZ weights; official default (1,1,1).", GH_ParamAccess.item, new Vector3d(1.0, 1.0, 1.0));
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ExtraColorInitialParameter(), "Initial", "I", "Connect to Extra Coloring Assembly.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		double destination = 0.0;
		double destination2 = 1.0;
		bool destination3 = false;
		bool destination4 = false;
		bool destination5 = false;
		bool destination6 = false;
		bool destination7 = false;
		Vector3d destination8 = new Vector3d(1.0, 1.0, 1.0);
		if (!da.GetData(0, ref destination3) || !da.GetData(1, ref destination) || !da.GetData(2, ref destination4) || !da.GetData(3, ref destination5) || !da.GetData(4, ref destination2) || !da.GetData(5, ref destination6) || !da.GetData(6, ref destination7) || !da.GetData(7, ref destination8))
		{
			return;
		}
		if (destination3 && !destination4 && (destination5 || destination6))
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Radius and XYZ require Initial Condition=true.");
		}
		ExtraColorInitialControls extraColorInitialControls = new ExtraColorInitialControls(destination, destination4, destination5, destination2, destination6, destination7, new Vector4d(destination8.X, destination8.Y, destination8.Z), destination3);
		try
		{
			extraColorInitialControls.Validate();
			da.SetData(0, new ExtraColorInitialGoo(extraColorInitialControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
