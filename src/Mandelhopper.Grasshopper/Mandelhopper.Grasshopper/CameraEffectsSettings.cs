using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class CameraEffectsSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    private const string PixelOriginName="Official Pixel Origin";
    private const string PixelOriginDescription="Use the Mandelbulber pixel origin in settled perspective renders.";
 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("ae017dc9-f9d5-48c9-8c7b-f61ca355c01b");

	public CameraEffectsSettings()
		: base("Camera Effects Settings", "Camera Effects", "Assemble Anti-Aliasing, Depth of Field and Stereo for Preview or Capture.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddParameter(new AntiAliasingParameter(), "Anti-Aliasing", "AA", "Optional Anti-Aliasing Settings.", GH_ParamAccess.item);
		p[0].Optional = true;
		p.AddParameter(new DepthOfFieldParameter(), "Depth of Field", "DOF", "Optional Depth of Field Settings.", GH_ParamAccess.item);
		p[1].Optional = true;
		p.AddParameter(new StereoParameter(), "Stereo", "S", "Optional Stereo Settings.", GH_ParamAccess.item);
		p[2].Optional = true;
        p.AddParameter(new NativeLensSettingParameter(),"Native Lens","Lens","Independent lens settings.",GH_ParamAccess.item);p[3].Optional=true;
        p.AddParameter(new PrimaryMcSettingParameter(),"Primary MC","MC","Independent primary MC settings.",GH_ParamAccess.item);p[4].Optional=true;
        p.AddParameter(new ImageOrientationSettingParameter(),"Orientation","O","Optional independent Image Orientation.",GH_ParamAccess.item);p[5].Optional=true;
        p.AddBooleanParameter(PixelOriginName,"PX",PixelOriginDescription,GH_ParamAccess.item,false);p[6].Optional=true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new CameraEffectsParameter(), "Camera Effects", "FX", "Connect to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		AntiAliasingGoo destination = new AntiAliasingGoo();
		DepthOfFieldGoo destination2 = new DepthOfFieldGoo();
		StereoGoo destination3 = new StereoGoo();
		da.GetData(0, ref destination);
		da.GetData(1, ref destination2);
		da.GetData(2, ref destination3);
		CameraEffectsControls cameraEffectsControls = new CameraEffectsControls(destination.Value, destination2.Value, destination3.Value);
		try
		{
			var lens=new NativeLensSettingGoo();var mc=new PrimaryMcSettingGoo();bool hasLens=da.GetData(3,ref lens),hasMc=da.GetData(4,ref mc);
            cameraEffectsControls=CameraSettingAssembly.Apply(cameraEffectsControls,hasLens?lens.Value:null,hasMc?mc.Value:null);var orientation=new ImageOrientationSettingGoo();if(da.GetData(5,ref orientation))cameraEffectsControls=cameraEffectsControls with{LegacyVerticalFlip=orientation.Value.LegacyVerticalFlip};
            bool officialPixelOrigin=false;
            if(Params.Input.Count>6)da.GetData(6,ref officialPixelOrigin);
            cameraEffectsControls=cameraEffectsControls with{OfficialPixelOrigin=officialPixelOrigin};
            cameraEffectsControls.Validate();
			da.SetData(0, new CameraEffectsGoo(cameraEffectsControls));
		}
		catch (Exception ex)
		{
			da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<CameraEffectsGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
    public override bool Read(GH_IO.Serialization.GH_IReader reader)
    {
        bool loaded=base.Read(reader);
        if(loaded&&Params.Input.Count==6)
        {
            var input=new global::Grasshopper.Kernel.Parameters.Param_Boolean
                {Name=PixelOriginName,NickName="PX",Description=PixelOriginDescription,Optional=true};
            input.SetPersistentData(false);
            Params.RegisterInputParam(input);
            Params.OnParametersChanged();
        }
        return loaded;
    }
}
