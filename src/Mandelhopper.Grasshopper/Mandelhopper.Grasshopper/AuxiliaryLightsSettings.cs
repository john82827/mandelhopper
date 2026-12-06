using System;
using System.Collections.Generic;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AuxiliaryLightsSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("cb23a13c-1171-4c34-a548-9065ff9f4d13");

	public AuxiliaryLightsSettings()
		: base("Auxiliary Lights", "Aux Lights", "Collect official auxiliary lights and an optional Random Lights distribution into Lighting Settings. More active lights increase shading cost.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddParameter(new AuxiliaryLightParameter(), "Lights", "L", "Directional, Point, Spot, Projection, and Beam light list.", GH_ParamAccess.list);
		p[0].Optional = true;
  p.AddParameter(new AuxiliaryLightsParameter(),"Random Distribution","R","Optional Random Lights settings; generated once per scene geometry/seed.",GH_ParamAccess.item);p[1].Optional=true;
	}

 public override bool Read(GH_IO.Serialization.GH_IReader reader){bool ok=base.Read(reader);if(ok&&Params.Input.Count==1){var input=new AuxiliaryLightsParameter{Name="Random Distribution",NickName="R",Access=GH_ParamAccess.item,Optional=true};Params.RegisterInputParam(input);Params.OnParametersChanged();}return ok;}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new AuxiliaryLightsParameter(), "Auxiliary Lights", "AL", "Connect to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		List<AuxiliaryLightGoo> list = new List<AuxiliaryLightGoo>();
		da.GetDataList(0, list);
		AuxiliaryLightingControls auxiliaryLightingControls = new AuxiliaryLightingControls(list.Select((AuxiliaryLightGoo x) => x.Value).ToArray());
  AuxiliaryLightsGoo random=new();if(da.GetData(1,ref random)){if(random.Value.Lights.Length>0){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"R accepts Random Lights distribution settings; explicit lights connect to L.");return;}auxiliaryLightingControls=new(auxiliaryLightingControls.Lights){RandomDistribution=random.Value.RandomDistribution};}
		try
		{
			auxiliaryLightingControls.Validate();
			da.SetData(0, new AuxiliaryLightsGoo(auxiliaryLightingControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
