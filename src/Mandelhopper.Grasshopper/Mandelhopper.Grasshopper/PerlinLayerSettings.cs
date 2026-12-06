using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinLayerSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	internal static readonly (string, int)[] Types = new(string, int)[6]
	{
		("Surface", 0),
		("Luminosity", 1),
		("Reflectance", 3),
		("Displacement", 2),
        ("Transparency Color", 4),
        ("Transparency Alpha", 5)
	};

	public override Guid ComponentGuid => new Guid("9db20fd6-2304-4aea-bf36-83fed9984724");

	public PerlinLayerSettings()
		: base("Perlin Layer", "Perlin Layer", "One Perlin material channel with its own complete field.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddIntegerParameter("Type", "T", "Connect a Value List to choose the material target.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Enabled", "E", "Enable this layer and its field.", GH_ParamAccess.item, @default: false);
		p.AddIntegerParameter("Seed", "S", "Official clouds random seed.", GH_ParamAccess.item, 12345);
		p.AddIntegerParameter("Octaves", "O", "Official perlin_noise_iterations, 1–100.", GH_ParamAccess.item, 5);
		p.AddVectorParameter("Period", "P", "Independent non-zero XYZ period.", GH_ParamAccess.item, new Vector3d(1.0, 1.0, 1.0));
		p.AddVectorParameter("Position Offset", "PO", "Independent octave shift vector.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddVectorParameter("Rotation", "R", "Independent XYZ rotation in degrees.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddNumberParameter("Value Offset", "VO", "Official noise value offset, -1–1.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Absolute", "A", "Apply the official absolute-value fold.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Intensity", "I", "Channel modulation intensity.", GH_ParamAccess.item, 1.0);
		p.AddBooleanParameter("Invert", "Inv", "Invert the generated noise value.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Channel Enabled","CE","Optional independent channel switch. Unconnected follows Enabled; Enabled controls the noise field.",GH_ParamAccess.item);p[11].Optional=true;
        p.AddNumberParameter("Volume Intensity","VI","Transparency color/alpha modulation inside a material; independent from surface Intensity.",GH_ParamAccess.item,1.0);
	}

    public override bool Read(GH_IO.Serialization.GH_IReader reader)
    {
        bool ok=base.Read(reader);
        if(ok && Params.Input.Count==11)
        {
            Params.RegisterInputParam(new global::Grasshopper.Kernel.Parameters.Param_Boolean
            {Name="Channel Enabled",NickName="CE",Access=GH_ParamAccess.item,Optional=true});
            Params.OnParametersChanged();
        }
        if(ok && Params.Input.Count==12)
        {
            var volume=new global::Grasshopper.Kernel.Parameters.Param_Number
            {Name="Volume Intensity",NickName="VI",Access=GH_ParamAccess.item,Optional=true};
            volume.SetPersistentData(1.0);
            Params.RegisterInputParam(volume);
            Params.OnParametersChanged();
        }
        return ok;
    }

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new PerlinLayerParameter(), "Perlin Layer", "L", "Connect to the material input with the same target name.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[0], Types);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ex.Message);
		}
		int destination = 0;
		int destination2 = 12345;
		int destination3 = 5;
		bool destination4 = false;
		bool destination5 = false;
		bool destination6 = false;
		double destination7 = 0.0;
		double destination8 = 1.0;
		Vector3d destination9 = new Vector3d(1.0, 1.0, 1.0);
		Vector3d destination10 = Vector3d.Zero;
		Vector3d destination11 = Vector3d.Zero;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination4) || !da.GetData(2, ref destination2) || !da.GetData(3, ref destination3) || !da.GetData(4, ref destination9) || !da.GetData(5, ref destination10) || !da.GetData(6, ref destination11) || !da.GetData(7, ref destination7) || !da.GetData(8, ref destination5) || !da.GetData(9, ref destination8) || !da.GetData(10, ref destination6))
		{
			return;
		}
		PerlinLayerType type = (PerlinLayerType)destination;
		PerlinLayerControls perlinLayerControls = new PerlinLayerControls(type, destination4, destination2, destination3, new Vector4d(destination9.X, destination9.Y, destination9.Z), new Vector4d(destination10.X, destination10.Y, destination10.Z), new Vector4d(destination11.X, destination11.Y, destination11.Z), destination7, destination5, destination8, destination6);
		bool channel=destination4;if(Params.Input.Count>11&&da.GetData(11,ref channel))perlinLayerControls=perlinLayerControls with{ChannelEnabled=channel};
        double volumeIntensity=1;
        if(Params.Input.Count>12)da.GetData(12,ref volumeIntensity);
        perlinLayerControls=perlinLayerControls with{VolumeIntensity=volumeIntensity};
		try
		{
			perlinLayerControls.Validate();
			base.Message = type.ToString();
			da.SetData(0, new PerlinLayerGoo(perlinLayerControls));
		}
		catch (Exception ex2)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex2.Message);
		}
	}
}
