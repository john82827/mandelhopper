using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class TextureLayerSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	internal static readonly (string, int)[] Types = new(string, int)[9]
	{
		("Color", 0),
		("Luminosity", 1),
		("Roughness", 3),
		("Reflectance", 5),
		("Diffusion", 2),
		("Normal Map", 4),
		("Displacement", 6),
        ("Transparency Color", 7),
        ("Transparency Alpha", 8)
	};

	private static readonly (string, int)[] Mappings = new(string, int)[4]
	{
		("Spherical", 0),
		("Cubic", 1),
		("Cylindrical", 2),
		("Planar", 3)
	};

	public override Guid ComponentGuid => new Guid("87349b1f-6a13-49b6-8323-6c34b9245d63");

	public TextureLayerSettings()
		: base("Texture Layer", "Texture Layer", "One texture channel with its own path, amount and mapping transform.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddIntegerParameter("Type", "T", "Connect a Value List to choose the material texture target.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Enabled", "E", "Enable this layer.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Amount", "A", "Intensity for color/luminosity/diffusion/roughness/reflectance, or height for normal/displacement.", GH_ParamAccess.item, 1.0);
		p.AddTextParameter("Path", "P", "Empty uses the corresponding official Mandelbulber 2.34 texture.", GH_ParamAccess.item, "");
		p.AddIntegerParameter("Mapping", "M", "Independent official texture mapping.", GH_ParamAccess.item, 3);
		p.AddVectorParameter("Center", "C", "Independent texture center.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddVectorParameter("Scale", "S", "Independent positive texture scale.", GH_ParamAccess.item, new Vector3d(1.0, 1.0, 1.0));
		p.AddVectorParameter("Rotation", "R", "Independent texture rotation in degrees.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddBooleanParameter("From Bumpmap", "B", "Normal Map only: convert grayscale with the official Sobel path.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Invert Green", "IG", "Normal Map only: invert its green channel.", GH_ParamAccess.item, @default: false);
        p.AddNumberParameter("Volume Amount","VA","Transparency Color/Alpha only: official interior texture intensity. Default1; active interior texture integration remains explicitly guarded until validated.",GH_ParamAccess.item,1);
	}
 public override bool Read(GH_IO.Serialization.GH_IReader r){bool ok=base.Read(r);if(ok&&Params.Input.Count==10){var p=new global::Grasshopper.Kernel.Parameters.Param_Number{Name="Volume Amount",NickName="VA",Access=GH_ParamAccess.item,Optional=true};p.SetPersistentData(1.0);Params.RegisterInputParam(p);Params.OnParametersChanged();}return ok;}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new TextureLayerParameter(), "Texture Layer", "L", "Connect to the material input with the same target name.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[0], Types);
			EnumValueListBinder.Populate(base.Params.Input[4], Mappings);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ex.Message);
		}
		int destination = 0;
		int destination2 = 3;
		bool destination3 = false;
		bool destination4 = false;
		bool destination5 = false;
		double destination6 = 1.0;
		string destination7 = "";
		Vector3d destination8 = Vector3d.Zero;
		Vector3d destination9 = new Vector3d(1.0, 1.0, 1.0);
		Vector3d destination10 = Vector3d.Zero;
		if (!da.GetData(0, ref destination))
		{
			return;
		}
		TextureLayerType textureLayerType = (TextureLayerType)destination;
		UpdateNormalOptions(textureLayerType);
		if (!da.GetData(1, ref destination3) || !da.GetData(2, ref destination6) || !PathInput.Get(this, da, 3, ref destination7) || !da.GetData(4, ref destination2) || !da.GetData(5, ref destination8) || !da.GetData(6, ref destination9) || !da.GetData(7, ref destination10) || (textureLayerType == TextureLayerType.NormalMap && (!da.GetData(8, ref destination4) || !da.GetData(9, ref destination5))))
		{
			return;
		}
		if (textureLayerType == TextureLayerType.Displacement && base.Params.Input[2].SourceCount == 0)
		{
			destination6 = 0.1;
		}
        double volume=1;da.GetData(10,ref volume);
		TextureLayerControls textureLayerControls = new TextureLayerControls(textureLayerType, destination3, destination6, destination7.Trim(), (MaterialTextureMapping)destination2, new Vector4d(destination8.X, destination8.Y, destination8.Z), new Vector4d(destination9.X, destination9.Y, destination9.Z), new Vector4d(destination10.X, destination10.Y, destination10.Z), destination4, destination5){VolumeAmount=volume};
		try
		{
			textureLayerControls.Validate();
			base.Message = textureLayerType.ToString();
			da.SetData(0, new TextureLayerGoo(textureLayerControls));
		}
		catch (Exception ex2)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex2.Message);
		}
	}

	internal void UpdateNormalOptions(TextureLayerType type)
	{
		bool flag = type == TextureLayerType.NormalMap;
		base.Params.Input[8].NickName = (flag ? "B" : "Null");
		base.Params.Input[8].Description = (flag ? "Normal Map only: convert grayscale with the official Sobel path." : "Null: only Normal Map uses From Bumpmap. This input is ignored for the selected type.");
		base.Params.Input[9].NickName = (flag ? "IG" : "Null");
		base.Params.Input[9].Description = (flag ? "Normal Map only: invert its green channel." : "Null: only Normal Map uses Invert Green. This input is ignored for the selected type.");
	}
}
