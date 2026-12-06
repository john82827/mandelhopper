using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorIterationSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("e5630732-5c21-4d29-823b-9cb57cac285b");

	public ExtraColorIterationSettings()
		: base("Extra Color Iteration", "Extra Iteration", "Official final-iteration add and multiply controls.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable iteration group.", GH_ParamAccess.item, @default: false);
		p.AddIntegerParameter("Start Iteration", "S", "Official i_start_value, 0–9999.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Add Enabled", "AE", "Add scale × iterations after Start; official default true.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Add Scale", "AS", "Iteration additive scale; default 1.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Multiply Enabled", "ME", "Multiply accumulated color by iteration scale.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Multiply Scale", "MS", "Multiplier slope; default 0.", GH_ParamAccess.item, 0.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ExtraColorIterationParameter(), "Iteration", "I", "Connect to Extra Coloring Assembly.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = true;
		bool destination3 = false;
		int destination4 = 0;
		double destination5 = 1.0;
		double destination6 = 0.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination4) || !da.GetData(2, ref destination2) || !da.GetData(3, ref destination5) || !da.GetData(4, ref destination3) || !da.GetData(5, ref destination6))
		{
			return;
		}
		ExtraColorIterationControls extraColorIterationControls = new ExtraColorIterationControls(destination, destination4, destination2, destination5, destination3, destination6);
		try
		{
			extraColorIterationControls.Validate();
			da.SetData(0, new ExtraColorIterationGoo(extraColorIterationControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
