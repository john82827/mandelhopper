using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorCurveSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("d7333a1c-2d71-40c2-9b37-a189649c54d2");

	public ExtraColorCurveSettings()
		: base("Extra Color Palette Curves", "Extra Curves", "Official final add, parabola, cosine, round and min/max palette controls.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official global_palette_false gate for final curve controls.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Add Curve", "AE", "Enable rational add curve.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Add Maximum", "AM", "Add curve maximum; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Add Spread", "AS", "Add curve spread; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Add Start", "AT", "Add curve start; default 0.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Parabola", "PE", "Enable parabolic addition.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Parabola Scale", "PS", "Parabola scale; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Parabola Start", "PT", "Parabola threshold; default 0. Official 2.34 subtracts Cosine Start inside this branch.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Cosine", "CE", "Enable cosine addition.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Cosine Period", "CP", "Cosine period; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Cosine Add", "CA", "Cosine amplitude; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Cosine Start", "CT", "Cosine threshold; default 0.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Round", "RE", "Quantize final color value.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Round Scale", "RS", "Quantization interval; default 1.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Minimum", "Min", "Final color-value minimum; default 0.", GH_ParamAccess.item, 0.0);
		p.AddNumberParameter("Maximum", "Max", "Final color-value maximum; default 1e6.", GH_ParamAccess.item, 1000000.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ExtraColorCurveParameter(), "Palette Curves", "C", "Connect to Extra Coloring Assembly.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		bool destination3 = false;
		bool destination4 = false;
		bool destination5 = false;
		double destination6 = 1.0;
		double destination7 = 1.0;
		double destination8 = 0.0;
		double destination9 = 1.0;
		double destination10 = 0.0;
		double destination11 = 1.0;
		double destination12 = 1.0;
		double destination13 = 0.0;
		double destination14 = 1.0;
		double destination15 = 0.0;
		double destination16 = 1000000.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination6) || !da.GetData(3, ref destination7) || !da.GetData(4, ref destination8) || !da.GetData(5, ref destination3) || !da.GetData(6, ref destination9) || !da.GetData(7, ref destination10) || !da.GetData(8, ref destination4) || !da.GetData(9, ref destination11) || !da.GetData(10, ref destination12) || !da.GetData(11, ref destination13) || !da.GetData(12, ref destination5) || !da.GetData(13, ref destination14) || !da.GetData(14, ref destination15) || !da.GetData(15, ref destination16))
		{
			return;
		}
		ExtraColorCurveControls extraColorCurveControls = new ExtraColorCurveControls(destination, destination2, destination6, destination7, destination8, destination3, destination9, destination10, destination4, destination11, destination12, destination13, destination5, destination14, destination15, destination16);
		try
		{
			extraColorCurveControls.Validate();
			da.SetData(0, new ExtraColorCurveGoo(extraColorCurveControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
