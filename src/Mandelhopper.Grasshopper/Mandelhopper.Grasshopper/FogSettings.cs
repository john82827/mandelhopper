using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class FogSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("f765bd67-7439-45b8-a3ea-684794978fac");

	public FogSettings()
		: base("Fog Settings", "Fog", "Assemble typed official Basic, Distance and Iteration Fog settings.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddParameter(new BasicFogParameter(), "Basic Fog", "B", "Optional Basic Fog Settings.", GH_ParamAccess.item);
		p[0].Optional = true;
		p.AddParameter(new DistanceFogParameter(), "Distance Fog", "D", "Optional Distance Fog Settings.", GH_ParamAccess.item);
		p[1].Optional = true;
		p.AddParameter(new IterationFogParameter(), "Iteration Fog", "I", "Optional Iteration Fog Settings.", GH_ParamAccess.item);
		p[2].Optional = true;
		p.AddParameter(new CloudsParameter(), "Clouds", "C", "Optional official Perlin Clouds Settings.", GH_ParamAccess.item);
		p[3].Optional = true;
		p.AddParameter(new VolumetricScatteringParameter(), "Scattering", "S", "Optional official Rayleigh/Mie volume scattering.", GH_ParamAccess.item);
		p[4].Optional = true;
		p.AddNumberParameter("Shadow Step Scale", "SS", "GH quality control; 1 preserves official adaptive shadow marching, higher values are faster/coarser.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("Shadow Max Steps", "SMS", "0 uses the render step limit; positive values cap Fog shadow march steps.", GH_ParamAccess.item, 0);
        p.AddParameter(new FogSamplingSettingParameter(), "Sampling", "Q", "Independent Fog Sampling Settings.", GH_ParamAccess.item);p[7].Optional=true;
        p.AddNumberParameter("Volume Step Factor","VF","Official volumetric_light_DE_Factor; independent from surface marching.1 default; higher coarsens volume integration.",GH_ParamAccess.item,1);p.AddNumberParameter("Cloud Light Boost","LB","Official cloud-density amplification of orbit-trap volume emission.",GH_ParamAccess.item,0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new FogParameter(), "Fog", "F", "Connect to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		BasicFogGoo destination = new BasicFogGoo();
		DistanceFogGoo destination2 = new DistanceFogGoo();
		IterationFogGoo destination3 = new IterationFogGoo();
		CloudsGoo destination4 = new CloudsGoo();
		VolumetricScatteringGoo destination5 = new VolumetricScatteringGoo();
		double destination6 = 1.0;
		int destination7 = 0;
		da.GetData(0, ref destination);
		da.GetData(1, ref destination2);
		da.GetData(2, ref destination3);
		da.GetData(3, ref destination4);
		da.GetData(4, ref destination5);
		if (!da.GetData(5, ref destination6) || !da.GetData(6, ref destination7))
		{
			return;
		}
		FogControls fogControls = new FogControls(destination.Value, destination2.Value, destination3.Value, destination4.Value, destination5.Value, destination6, destination7);
		try
		{
			var sampling=new FogSamplingSettingGoo();if(da.GetData(7,ref sampling)){sampling.Value.Validate();fogControls=fogControls with{LightingSampleStride=sampling.Value.Stride};}
            double factor=1,boost=0;if(Params.Input.Count>8)da.GetData(8,ref factor);if(Params.Input.Count>9)da.GetData(9,ref boost);fogControls=fogControls with{VolumetricStepFactor=factor,CloudsLightsBoost=boost};
            fogControls.Validate();
			da.SetData(0, new FogGoo(fogControls));
		}
		catch (Exception ex)
		{
			da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<FogGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
