using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class StereoSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	private static readonly (string Name, int Value)[] Modes = new(string, int)[3]
	{
		("Left / Right", 0),
		("Top / Bottom", 1),
		("Red / Cyan", 2)
	};

	public override Guid ComponentGuid => new Guid("735247eb-95c0-478b-8052-bad613baef3e");

	public StereoSettings()
		: base("Stereo Settings", "Stereo", "Official left/right, top/bottom and red/cyan stereoscopic camera controls. Connect to Camera Effects.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable stereoscopic rendering.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Eye Distance", "D", "World-space eye offset; default 0.1.", GH_ParamAccess.item, 0.1);
		p.AddIntegerParameter("Mode", "M", "Connect a Value List to populate official modes.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Swap Eyes", "S", "Swap left and right eye offsets.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Infinite Correction", "C", "Official convergence correction, 0–10.", GH_ParamAccess.item, 0.0);
        p.AddBooleanParameter("Official Pixel Rays","OR","Use official ray-dependent eye offsets, convergence, panorama pole reduction and cut-fisheye eye law. Required with MC or Native Lens. Existing saved components retain their earlier camera model.",GH_ParamAccess.item,true);p[5].Optional=true;
        p.AddBooleanParameter("Fit Image","FI","True packs both eye views into the requested W/H, matching official images. False keeps full W/H per eye, increasing packed output dimensions. Existing saved components retain their earlier dimensions.",GH_ParamAccess.item,true);p[6].Optional=true;
	}

 public override bool Read(GH_IO.Serialization.GH_IReader reader){bool legacy=reader.FindChunk("param_input",5) is null&&(reader.FindChunk("ParameterData") is not{} data||data.GetInt32("InputCount")==5);bool ok=base.Read(reader);if(ok&&Params.Input.Count==5){foreach(var name in new[]{("Official Pixel Rays","OR"),("Fit Image","FI")}){var p=new global::Grasshopper.Kernel.Parameters.Param_Boolean{Name=name.Item1,NickName=name.Item2,Access=GH_ParamAccess.item,Optional=true};p.SetPersistentData(false);Params.RegisterInputParam(p);}Params.OnParametersChanged();}if(ok&&legacy&&Params.Input.Count==7){for(int i=5;i<7;i++){var p=(global::Grasshopper.Kernel.Parameters.Param_Boolean)Params.Input[i];p.PersistentData.Clear();p.SetPersistentData(false);}}return ok;}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new StereoParameter(), "Stereo", "S", "Connect to Camera Effects.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[2], Modes);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ex.Message);
		}
		bool destination = false;
		bool destination2 = false;
		double destination3 = 0.1;
		double destination4 = 0.0;
		int destination5 = 0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination5) || !da.GetData(3, ref destination2) || !da.GetData(4, ref destination4))
		{
			return;
		}
		bool official=true,fit=true;da.GetData(5,ref official);da.GetData(6,ref fit);StereoControls stereoControls = new StereoControls(destination, destination3, (StereoMode)destination5, destination2, destination4,fit){OfficialRays=official};
		try
		{
			stereoControls.Validate();
			da.SetData(0, new StereoGoo(stereoControls));
		}
		catch (Exception ex2)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex2.Message);
		}
	}
}
