// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;

// Authoring fragments are distinct from a full Capture Preset. Apply=False
// means inherit the collector's Camera Effects; Apply=True may explicitly clear.
public sealed record NativeLensSetting(bool Apply=false, ProjectionLensControls? Lens=null)
{
 public void Validate(){if(Apply)Lens?.Validate();}
}
public sealed record PrimaryMcSetting(bool Apply=false, MonteCarloControls? Controls=null)
{
 public void Validate(){if(Apply){if(Controls is null)throw new ArgumentException("Applied Primary MC settings require controls.");Controls.Validate();}}
}
public sealed class NativeLensSettingGoo:TextureSettingsGoo<NativeLensSetting>
{
 public NativeLensSettingGoo():base(new()){}public NativeLensSettingGoo(NativeLensSetting v):base(v){}
 public override string TypeName=>"Native Lens Settings";public override string TypeDescription=>"Independent lens authoring; no source Preset required.";
 protected override void Validate(NativeLensSetting v)=>v.Validate();protected override TextureSettingsGoo<NativeLensSetting> Copy(NativeLensSetting v)=>new NativeLensSettingGoo(v);
 public override string ToString()=>Value.Apply?Value.Lens is null?"Perspective / viewport lens":"Native lens":"Inherit camera lens";
}
public sealed class PrimaryMcSettingGoo:TextureSettingsGoo<PrimaryMcSetting>
{
 public PrimaryMcSettingGoo():base(new()){}public PrimaryMcSettingGoo(PrimaryMcSetting v):base(v){}
 public override string TypeName=>"Primary MC Settings";public override string TypeDescription=>"Independent primary sampling, denoising, soft shadows and GI authoring.";
 protected override void Validate(PrimaryMcSetting v)=>v.Validate();protected override TextureSettingsGoo<PrimaryMcSetting> Copy(PrimaryMcSetting v)=>new PrimaryMcSettingGoo(v);
 public override string ToString()=>Value.Apply?Value.Controls?.Enabled==true?"Primary MC settings":"Primary MC off":"Inherit primary MC";
}
public sealed class NativeLensSettingParameter:HiddenTextureParameter<NativeLensSettingGoo>
{public NativeLensSettingParameter():base(new("Native Lens Settings","Lens","Independent camera lens settings","Mandelhopper","04 Scene & Settings"),new("f3577a01-871d-4f5c-a177-4e2ba3570011")){} }
public sealed class PrimaryMcSettingParameter:HiddenTextureParameter<PrimaryMcSettingGoo>
{public PrimaryMcSettingParameter():base(new("Primary MC Settings","MC","Independent primary MC settings","Mandelhopper","04 Scene & Settings"),new("f3577a01-871d-4f5c-a177-4e2ba3570012")){} }

public static class CameraSettingAssembly
{
 public static CameraEffectsControls Apply(CameraEffectsControls source,NativeLensSetting? lens,PrimaryMcSetting? mc)
 {
  lens?.Validate();mc?.Validate();var result=source;
  if(lens?.Apply==true)result=result with{Lens=lens.Lens};
  if(mc?.Apply==true)result=result with{MonteCarlo=mc.Controls};
  // AA/DOF/Stereo, legacy flip and unspecified settings remain intact.
  if(lens?.Apply==true||mc?.Apply==true)result.Validate();
  return result;
 }
}

public sealed class NativeLensAuthoringSettings:MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public NativeLensAuthoringSettings():base("Native Lens Settings","Native Lens Settings","Build independent lens settings for Capture Preset. No source Preset required.","Mandelhopper","04 Scene & Settings"){}
 public override Guid ComponentGuid=>new("f3577a01-871d-4f5c-a177-4e2ba3570001");public override GH_Exposure Exposure=>GH_Exposure.tertiary;
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddBooleanParameter("Enabled","E","False inherits Camera Effects lens; True applies Mode.",GH_ParamAccess.item,false);p.AddIntegerParameter("Mode","M","0 viewport/perspective,1 fisheye,2 equirectangular,3 cut fisheye.",GH_ParamAccess.item,2);p.AddNumberParameter("FOV Degrees","FOV","Official full FOV in degrees.",GH_ParamAccess.item,360);}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new NativeLensSettingParameter(),"Native Lens","Lens","Named settings parameter → Capture Preset Native Lens input.",GH_ParamAccess.item);
 protected override void BeforeSolveInstance(){base.BeforeSolveInstance();EnumValueListBinder.Populate(Params.Input[1],new(string,int)[]{("Viewport / Perspective",0),("Fisheye",1),("Equirectangular",2),("Cut Fisheye",3)});}
 protected override void SolveInstance(IGH_DataAccess da){bool e=false;int mode=2;double fov=360;if(!da.GetData(0,ref e)||!da.GetData(1,ref mode)||!da.GetData(2,ref fov))return;try{if(e&&(mode<0||mode>3))throw new ArgumentException("Lens Mode0..3 required.");var result=new NativeLensSetting(e,mode==0?null:new(mode,fov));result.Validate();da.SetData(0,new NativeLensSettingGoo(result));Message=e?"Lens settings":"Inherit lens";}catch(Exception ex){da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<NativeLensSettingGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}
}

