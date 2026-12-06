using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public abstract class PerlinNoiseChannelComponent(string name, string nickname, string description, Guid guid) : MandelhopperComponent(name, nickname, description, "Mandelhopper", "03 Surface & Light")
{
	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public override Guid ComponentGuid => guid;



	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable this Perlin channel.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Intensity", "I", "Official channel intensity, default 1.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Invert", "Inv", "Use 1 - noise.", GH_ParamAccess.item, @default: false);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new PerlinNoiseChannelParameter(), "Channel", "C", "Connect to the matching Perlin Noise Assembly input.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		double destination3 = 1.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination2))
		{
			return;
		}
		PerlinNoiseChannelControls perlinNoiseChannelControls = new PerlinNoiseChannelControls(destination, destination3, destination2);
		try
		{
			perlinNoiseChannelControls.Validate();
			da.SetData(0, new PerlinNoiseChannelGoo(perlinNoiseChannelControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
