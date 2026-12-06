using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorOrbitSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("56f6ffca-2a47-49b8-943d-85d948877962");

	public ExtraColorOrbitSettings()
		: base("Extra Color Orbit / Radius", "Extra Orbit", "Official orbit trap, auxiliary color, radius and radius/DE sources.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Orbit Trap", "OT", "Use the selected Fractal Coloring Source orbit minimum; official default true.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Orbit Weight", "OW", "Orbit trap weight; default 1.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Auxiliary Color", "AC", "Use formula auxiliary color. Mandelbulb supplies its official constant initial value unless a formula changes it.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Auxiliary Weight", "AW", "Formula auxiliary color weight; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Hybrid Auxiliary Weight", "HAW", "Hybrid transform auxiliary color weight; default 0.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Radius", "R", "Use final escape-orbit radius. This value can change sharply; reduce RW or Gradient Settings Coloring Speed for broader bands.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Radius Weight", "RW", "Final radius weight; official default 1. Small values reduce dense palette repetition.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Radius Squared", "R2", "Modifier for Radius: square it before weighting. Has no effect unless R=true.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Radius / 1e13", "R13", "Modifier for Radius: divide by 1e13 before optional squaring. Intended for enormous coordinates and has no effect unless R=true.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Radius / DE", "RDE", "Use final escape radius divided by formula derivative DE. Analytic Mandelbulb may produce a small or nearly uniform ratio; adjust DW.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Radius / DE Weight", "DW", "Radius/DE weight; official default 1.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Radius / DE Squared", "D2", "Modifier for Radius/DE: square radius before dividing by DE. Has no effect unless RDE=true.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Radius / DE / 1e13", "D13", "Modifier for Radius/DE: divide radius by 1e13 before optional squaring and DE division. Has no effect unless RDE=true.", GH_ParamAccess.item, @default: false);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ExtraColorOrbitParameter(), "Orbit / Radius", "O", "Connect to Extra Coloring Assembly.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = true;
		bool destination2 = false;
		bool destination3 = false;
		bool destination4 = false;
		bool destination5 = false;
		bool destination6 = false;
		bool destination7 = false;
		bool destination8 = false;
		double destination9 = 1.0;
		double destination10 = 1.0;
		double destination11 = 0.0;
		double destination12 = 1.0;
		double destination13 = 1.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination9) || !da.GetData(2, ref destination2) || !da.GetData(3, ref destination10) || !da.GetData(4, ref destination11) || !da.GetData(5, ref destination3) || !da.GetData(6, ref destination12) || !da.GetData(7, ref destination4) || !da.GetData(8, ref destination5) || !da.GetData(9, ref destination6) || !da.GetData(10, ref destination13) || !da.GetData(11, ref destination7) || !da.GetData(12, ref destination8))
		{
			return;
		}
		if (!destination3 && (destination4 || destination5))
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "R2 and R13 modify Radius and require R=true.");
		}
		if (!destination6 && (destination7 || destination8))
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "D2 and D13 modify Radius/DE and require RDE=true.");
		}
		if (destination3 && destination5)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, "R13 divides by 1e13; at ordinary Mandelbulb scale its contribution is intentionally almost zero.");
		}
		if (destination6 && destination8)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, "D13 divides the radius by 1e13; at ordinary Mandelbulb scale its contribution is intentionally almost zero.");
		}
		ExtraColorOrbitControls extraColorOrbitControls = new ExtraColorOrbitControls(destination, destination9, destination2, destination10, destination11, destination3, destination12, destination4, destination5, destination6, destination13, destination7, destination8);
		try
		{
			extraColorOrbitControls.Validate();
			da.SetData(0, new ExtraColorOrbitGoo(extraColorOrbitControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
