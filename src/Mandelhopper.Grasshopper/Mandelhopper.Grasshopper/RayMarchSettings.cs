using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class RayMarchSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    private const string StepJitterName="Official Primary Step Jitter";
    private const string StepJitterDescription="Use Mandelbulber's primary march step jitter in the settled render.";
 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("f7d095ee-4967-418a-991d-1c494cc202d6");

	public RayMarchSettings()
		: base("Ray March Settings", "March Settings", "Connected inputs override the Field's March Profile; unconnected inputs inherit it.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddIntegerParameter("Steps", "S", "Maximum ray march steps per pixel.", GH_ParamAccess.item, 512);
		p.AddNumberParameter("Distance", "D", "Maximum ray distance. Zero uses the viewport range.", GH_ParamAccess.item, 0.0);
		p.AddNumberParameter("Detail", "Q", "Pixel hit threshold divisor; higher values resolve finer detail.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("DE Factor", "DE", "Distance-estimate step multiplier. Connect to override the Field March Profile; official example scenes use 0.194984 for Mandelbulb 2 and 0.158489 for Mandelbulb 3.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Normal Smoothness", "N", "Distance-sample normal radius multiplier. The discontinuous Mandelbox Formula Profile uses geometric fold-cut normals at unresolved cuts; use Official Distance Samples to apply this radius there.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("Normal Method", "NM", "Formula Profile automatically resolves discontinuous Mandelbox normals. Official Distance Samples uses the original six-distance stencil. Connect a Value List to override the Field March Profile.", GH_ParamAccess.item, 0);
		p.AddIntegerParameter("Distance Method", "PM", "Empty input uses the Field profile: Newton Pow3 and Tails use Official Delta, supported polynomials use Orbit Jacobian, and remaining formulas use Official Analytic. Connect a Value List to override.", GH_ParamAccess.item, 0);
        p.AddParameter(new MarchPrecisionSettingParameter(),"Precision","P","Independent March Precision settings.",GH_ParamAccess.item);p[7].Optional=true;
        p.AddParameter(new NearClipSettingParameter(),"Near Clip","NC","Independent Near Clip settings.",GH_ParamAccess.item);p[8].Optional=true;
        p.AddBooleanParameter(StepJitterName,"J",StepJitterDescription,GH_ParamAccess.item,false);p[9].Optional=true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new RenderControlsParameter(), "Settings", "S", "Connect to Preview or Capture Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		if (base.Params.Input.Count > 5)
		{
			EnumValueListBinder.Populate(base.Params.Input[5], new global::_003C_003Ez__ReadOnlyArray<(string, int)>(new(string, int)[2]
			{
				("Formula Profile", 0),
				("Official Distance Samples", 1)
			}));
		}
		EnumValueListBinder.Populate(base.Params.Input[6], new global::_003C_003Ez__ReadOnlyArray<(string, int)>(new(string, int)[3]
		{
			("Orbit Jacobian", 0),
			("Official Analytic", 1),
			("Official Delta", 2)
		}));
		int destination = 512;
		int destination2 = 0;
		int destination3 = 0;
		double destination4 = 0.0;
		double destination5 = 1.0;
		double destination6 = 1.0;
		double destination7 = 1.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination4) || !da.GetData(2, ref destination5) || !da.GetData(3, ref destination6) || !da.GetData(4, ref destination7) || (base.Params.Input.Count > 5 && !da.GetData(5, ref destination2)) || !da.GetData(6, ref destination3))
		{
			return;
		}
        int mask = 0;
        for (int input = 0; input < 7; input++) if (Params.Input[input].SourceCount > 0) mask |= 1 << input;
		RenderControls renderControls = new RenderControls(destination, destination4, destination5, destination6, destination7, (SurfaceNormalMethod)destination2, (PolynomialDistanceMethod)destination3, mask);
		try
		{
            bool jitter=false;
            if(Params.Input.Count>9)da.GetData(9,ref jitter);
            renderControls=renderControls with{OfficialPrimaryStepJitter=jitter};
			var precision=new MarchPrecisionSettingGoo();var near=new NearClipSettingGoo();bool hasPrecision=da.GetData(7,ref precision),hasNear=da.GetData(8,ref near);
            renderControls=MarchSettingAssembly.Apply(renderControls,hasPrecision?precision.Value:null,hasNear?near.Value:null);
			da.SetData(0, new RenderControlsGoo(renderControls));
		}
		catch (ArgumentException ex)
		{
			da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<RenderControlsGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
    public override bool Read(GH_IO.Serialization.GH_IReader reader)
    {
        bool loaded=base.Read(reader);
        if(loaded&&Params.Input.Count==9)
        {
            var input=new global::Grasshopper.Kernel.Parameters.Param_Boolean
                {Name=StepJitterName,NickName="J",Description=StepJitterDescription,Optional=true};
            input.SetPersistentData(false);
            Params.RegisterInputParam(input);
            Params.OnParametersChanged();
        }
        return loaded;
    }
}
