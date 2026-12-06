using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class FastAmbientOcclusionSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("13e80cd9-a04a-48ca-9943-f704e1d4b8c0");

	public FastAmbientOcclusionSettings()
		: base("Fast Ambient Occlusion Settings", "Fast AO", "Official DE-sampled Fast ambient occlusion.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Official ambient_occlusion_enabled; default false.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Intensity", "I", "Official ambient_occlusion; default 1.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("Quality", "Q", "Official quality 1–10; Fast AO uses approximately Q squared DE samples.", GH_ParamAccess.item, 4);
		p.AddNumberParameter("Tune", "T", "Official ambient_occlusion_fast_tune, 1e-5–1e5.", GH_ParamAccess.item, 1.0);
		p.AddColourParameter("Color", "C", "Official AO color.", GH_ParamAccess.item, Color.White);
		p.AddBooleanParameter("Random", "RND", "Official SSAO_random_mode (screen-space sample jitter of upstream's fast AO).", GH_ParamAccess.item, false); p[p.ParamCount - 1].Optional = true;
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new AmbientOcclusionParameter(), "Ambient Occlusion", "AO", "Connect directly to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		double destination2 = 1.0;
		double destination3 = 1.0;
		int destination4 = 4;
		Color destination5 = Color.White;
		if (da.GetData(0, ref destination) && da.GetData(1, ref destination2) && da.GetData(2, ref destination4) && da.GetData(3, ref destination3) && da.GetData(4, ref destination5))
		{
			bool random = false; if (Params.Input.Count > 5) da.GetData(5, ref random);
			Set(new AmbientOcclusionControls(destination, AmbientOcclusionMode.Fast, destination2, destination4, destination3, new Vector4d((double)(int)destination5.R / 255.0, (double)(int)destination5.G / 255.0, (double)(int)destination5.B / 255.0, 1.0), ScreenSpaceRandom: random), da);
		}
	}

	private void Set(AmbientOcclusionControls v, IGH_DataAccess da)
	{
		try
		{
			v.Validate();
			da.SetData(0, new AmbientOcclusionGoo(v));
		}
		catch (ArgumentException ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
