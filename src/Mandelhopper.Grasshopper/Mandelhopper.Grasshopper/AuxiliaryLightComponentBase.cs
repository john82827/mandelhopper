using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public abstract class AuxiliaryLightComponentBase(string name, string nickname, string description, AuxiliaryLightType type, Guid guid) : MandelhopperComponent(name, nickname, description, "Mandelhopper", "03 Surface & Light")
{
 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	private static readonly (string Name, int Value)[] Decays = new(string, int)[3]
	{
		("1/r", 0),
		("1/r²", 1),
		("1/r³", 2)
	};

	public override Guid ComponentGuid => guid;



	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable this light.", GH_ParamAccess.item, @default: true);
		p.AddPointParameter("Position", "P", "Official light position; camera-relative when RC is True.", GH_ParamAccess.item, new Point3d(3.0, -3.0, 3.0));
		p.AddBooleanParameter("Relative to Camera", "RC", "Interpret Position and Target in the active camera basis.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Use Target Point", "UT", "Aim from Position toward Target. When False, use Rotation.", GH_ParamAccess.item, @default: true);
		p.AddPointParameter("Target", "T", "Official target point; Beam samples along Position–Target.", GH_ParamAccess.item, Point3d.Origin);
		p.AddVectorParameter("Rotation", "R", "Official non-directional light rotation in degrees.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddColourParameter("Color", "C", "Official light color.", GH_ParamAccess.item, Color.White);
		p.AddNumberParameter("Intensity", "I", (type == AuxiliaryLightType.Spot) ? "Official spot intensity with 10× scaling." : "Official light intensity.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("Decay", "D", "Non-directional decay. Connect a Value List to populate 1/r, 1/r² and 1/r³.", GH_ParamAccess.item, 1);
		p.AddNumberParameter("Size", "S", "Official source size; currently affects the Spot tip and is retained for visible/Monte Carlo light paths.", GH_ParamAccess.item, 0.5);
		p.AddBooleanParameter("Cast Shadows", "SH", "Cast an independent auxiliary shadow.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Soft Shadow Cone", "SC", "Official soft-shadow cone in degrees; 0 is hard.", GH_ParamAccess.item, 1.0);
		if (type == AuxiliaryLightType.Spot)
		{
			p.AddNumberParameter("Cone Angle", "CA", "Official cone_angle in degrees.", GH_ParamAccess.item, 10.0);
			p.AddNumberParameter("Cone Soft Angle", "CSA", "Official cone_soft_angle in degrees.", GH_ParamAccess.item, 1.0);
		}
		else if (type == AuxiliaryLightType.Projection)
		{
			p.AddBooleanParameter("Repeat Texture", "RT", "Repeat outside the projection rectangle.", GH_ParamAccess.item, @default: false);
			p.AddNumberParameter("Horizontal Angle", "HA", "Official projection_horizonal_angle, 0–179.9 degrees.", GH_ParamAccess.item, 60.0);
			p.AddNumberParameter("Vertical Angle", "VA", "Official projection_vertical_angle, 0–179.9 degrees.", GH_ParamAccess.item, 60.0);
			p.AddTextParameter("Texture Path", "TP", "Empty uses official water_caustics.jpg.", GH_ParamAccess.item, "");
		}
		p.AddBooleanParameter("Penetrating", "PN", "Use official distance-weighted penetrating shadows.", GH_ParamAccess.item, @default: true);
		if (type == AuxiliaryLightType.Beam)
		{
			p.AddIntegerParameter("Beam Samples", "BS", "Independent Position–Target samples per settled pixel. More samples reduce beam grain.", GH_ParamAccess.item, 16);
		}
        p.AddBooleanParameter("Visible Source","VE","Show this light source independently of its illumination. False(default) disables visible emission.",GH_ParamAccess.item,false);
        p.AddNumberParameter("Visibility","V","Visible-source emission multiplier when VE=True;0 disables. Does not change lighting intensity.",GH_ParamAccess.item,1);
        if(type==AuxiliaryLightType.Directional)p.AddNumberParameter("Contour Sharpness","CS","Sharpness of this directional light's visible sky disc; used only when VE=True.",GH_ParamAccess.item,1);
        p.AddBooleanParameter("Volumetric","VOL","Emit light throughout the scene volume, independently of visible-source VE.",GH_ParamAccess.item,false);p.AddNumberParameter("Volumetric Visibility","VV","Official volumetric_visibility.",GH_ParamAccess.item,1);p.AddIntegerParameter("Official Index","OI","Upstream light number light<N> for the official kernel path (0 = automatic, next free number from 2). Fract Scene sets the loaded file's number. No effect on the Mandelhopper engine.",GH_ParamAccess.item,0);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new AuxiliaryLightParameter(), "Light", "L", "Connect one or more lights to Auxiliary Lights.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[8], Decays);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ex.Message);
		}
		bool destination = true;
		bool destination2 = false;
		bool destination3 = true;
		bool destination4 = true;
		bool destination5 = true;
		bool destination6 = false;
		Point3d destination7 = new Point3d(3.0, -3.0, 3.0);
		Point3d destination8 = Point3d.Origin;
		Vector3d destination9 = Vector3d.Zero;
		Color destination10 = Color.White;
		double destination11 = 1.0;
		double destination12 = 0.5;
		double destination13 = 1.0;
		double destination14 = 10.0;
		double destination15 = 1.0;
		double destination16 = 60.0;
		double destination17 = 60.0;
		string destination18 = "";
		int destination19 = 1;
		int destination20 = 16;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination7) || !da.GetData(2, ref destination2) || !da.GetData(3, ref destination3) || !da.GetData(4, ref destination8) || !da.GetData(5, ref destination9) || !da.GetData(6, ref destination10) || !da.GetData(7, ref destination11) || !da.GetData(8, ref destination19) || !da.GetData(9, ref destination12) || !da.GetData(10, ref destination4) || !da.GetData(11, ref destination13) || (type == AuxiliaryLightType.Spot && (!da.GetData(12, ref destination14) || !da.GetData(13, ref destination15))) || (type == AuxiliaryLightType.Projection && (!da.GetData(12, ref destination6) || !da.GetData(13, ref destination16) || !da.GetData(14, ref destination17) || !PathInput.Get(this, da, 15, ref destination18))))
		{
			return;
		}
		int index = ((type == AuxiliaryLightType.Spot) ? 14 : ((type == AuxiliaryLightType.Projection) ? 16 : 12));
		if (!da.GetData(index, ref destination5) || (type == AuxiliaryLightType.Beam && !da.GetData(13, ref destination20)))
		{
			return;
		}
		AuxiliaryLightControls auxiliaryLightControls = new AuxiliaryLightControls(destination, type, new Vector4d(destination7.X, destination7.Y, destination7.Z), destination2, destination3, new Vector4d(destination8.X, destination8.Y, destination8.Z), new Vector4d(destination9.X, destination9.Y, destination9.Z), new Vector4d((double)(int)destination10.R / 255.0, (double)(int)destination10.G / 255.0, (double)(int)destination10.B / 255.0, 1.0), destination11, (LightDecay)destination19, destination14, destination15, destination12, destination4, destination13, destination5, destination6, destination16, destination17, destination18.Trim(), destination20);
		try
		{
            int appearanceIndex=Params.Input.FindIndex(p=>p.NickName=="VE");
            bool visible=false;double visibility=1,contour=1;
            if(!da.GetData(appearanceIndex,ref visible)||!da.GetData(appearanceIndex+1,ref visibility)||type==AuxiliaryLightType.Directional&&!da.GetData(appearanceIndex+2,ref contour))return;
            auxiliaryLightControls=auxiliaryLightControls with{Visibility=visible?visibility:0,ContourSharpness=contour};
			bool vol=false;double vv=1;int vi=Params.Input.FindIndex(p=>p.NickName=="VOL");if(vi>=0)da.GetData(vi,ref vol);vi=Params.Input.FindIndex(p=>p.NickName=="VV");if(vi>=0)da.GetData(vi,ref vv);auxiliaryLightControls=auxiliaryLightControls with{Volumetric=vol,VolumetricVisibility=vv};int officialIndex=0;int oi=Params.Input.FindIndex(p=>p.NickName=="OI");if(oi>=0)da.GetData(oi,ref officialIndex);auxiliaryLightControls=auxiliaryLightControls with{OfficialIndex=officialIndex};
            auxiliaryLightControls.Validate();
			da.SetData(0, new AuxiliaryLightGoo(auxiliaryLightControls));
		}
		catch (Exception ex2)
		{
            da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<AuxiliaryLightGoo>());
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex2.Message);
		}
	}

 

 
}
