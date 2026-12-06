using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColoringSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("72c4d4f2-3b6a-460d-b29d-3a823aeeec5a");

	public ExtraColoringSettings()
		: base("Extra Coloring Assembly", "Extra Coloring", "Assemble Mandelbulber Extra Coloring sources and final controls for Gradient Settings.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Use official Extra Coloring instead of the formula-specific default color index.", GH_ParamAccess.item, @default: false);
		p.AddParameter(new ExtraColorInitialParameter(), "Initial Condition", "IC", "Optional Extra Color Initial Condition.", GH_ParamAccess.item);
		p[1].Optional = true;
		p.AddParameter(new ExtraColorOrbitParameter(), "Orbit / Radius", "OR", "Optional orbit, auxiliary, radius and radius/DE sources.", GH_ParamAccess.item);
		p[2].Optional = true;
		p.AddParameter(new ExtraColorXyzParameter(), "XYZ Bias", "XYZ", "Optional final-orbit XYZ source.", GH_ParamAccess.item);
		p[3].Optional = true;
		p.AddParameter(new ExtraColorIterationParameter(), "Iteration", "I", "Optional iteration controls.", GH_ParamAccess.item);
		p[4].Optional = true;
		p.AddParameter(new ExtraColorCurveParameter(), "Palette Curves", "C", "Optional final curve and clamp controls.", GH_ParamAccess.item);
		p[5].Optional = true;
        p.AddParameter(new HybridColorWeightsParameter(),"Hybrid Colors","H","Optional independent historic Hybrid color weights; used when Enabled=False.",GH_ParamAccess.item);p[6].Optional=true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ExtraColoringParameter(), "Extra Coloring", "EC", "Connect to Gradient Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		ExtraColorInitialGoo destination2 = new ExtraColorInitialGoo();
		ExtraColorOrbitGoo destination3 = new ExtraColorOrbitGoo();
		ExtraColorXyzGoo destination4 = new ExtraColorXyzGoo();
		ExtraColorIterationGoo destination5 = new ExtraColorIterationGoo();
		ExtraColorCurveGoo destination6 = new ExtraColorCurveGoo();
		if (!da.GetData(0, ref destination))
		{
			return;
		}
		da.GetData(1, ref destination2);
		da.GetData(2, ref destination3);
		da.GetData(3, ref destination4);
		da.GetData(4, ref destination5);
		da.GetData(5, ref destination6);
		ExtraColoringControls extraColoringControls = new ExtraColoringControls(destination, destination2.Value, destination3.Value, destination4.Value, destination5.Value, destination6.Value);
		try
		{
            var hybrid=new HybridColorWeightsGoo();if(da.GetData(6,ref hybrid))extraColoringControls=extraColoringControls with{HybridWeights=hybrid.Value};
			extraColoringControls.Validate();
            Message=extraColoringControls.Enabled&&extraColoringControls.HybridWeights?.Enabled==true?"Extra takes priority":"";
			da.SetData(0, new ExtraColoringGoo(extraColoringControls));
		}
		catch (Exception ex)
		{
            da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<ExtraColoringGoo>());
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
