// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Grasshopper.Kernel;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
public sealed class CameraDispersionGoo:TextureSettingsGoo<CameraDispersionControls>{public CameraDispersionGoo():base(new()){}public CameraDispersionGoo(CameraDispersionControls v):base(v){}public override string ToString()=>"MC Camera Dispersion";public override string TypeName=>"MC Camera Dispersion";public override string TypeDescription=>"Official wavelength-weighted primary rays and refractive dispersion.";protected override void Validate(CameraDispersionControls v)=>v.Validate();protected override TextureSettingsGoo<CameraDispersionControls> Copy(CameraDispersionControls v)=>new CameraDispersionGoo(v);}
public sealed class CameraDispersionParameter:HiddenTextureParameter<CameraDispersionGoo>{public CameraDispersionParameter():base(new("MC Camera Dispersion","CD","Official camera/IOR dispersion.","Mandelhopper","04 Scene & Settings"),new Guid("a0690000-a306-4f02-b22b-a06900000003")){} }
public sealed class CameraDispersionSettings:MandelhopperComponent{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public CameraDispersionSettings():base("MC Camera Dispersion","MC Dispersion","Official spectral primary-ray sampling, camera dispersion and wavelength-dependent refractive IOR. Connect to Primary MC Settings CD.","Mandelhopper","04 Scene & Settings"){}
 public override Guid ComponentGuid=>new("a0690000-a306-4f02-b22b-a06900000004");
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddBooleanParameter("Enabled","E","Enable wavelength sampling; default False. Settled/Capture MC only.",GH_ParamAccess.item,false);p.AddNumberParameter("Dispersion Gain","DG","Official IOR dispersion gain,1e-15..1000, default1. Q2 optics require less than100 to retain positive IOR factors.",GH_ParamAccess.item,1);p.AddNumberParameter("Camera Dispersion","CD","Official camera ray perturbation strength,1e-15..1000, default1.",GH_ParamAccess.item,1);}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new CameraDispersionParameter(),"Camera Dispersion","CD","Connect to Primary MC Settings CD.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess d){try{bool e=false;double gain=1,camera=1;if(!d.GetData(0,ref e)||!d.GetData(1,ref gain)||!d.GetData(2,ref camera))return;var v=new CameraDispersionControls(e,gain,camera);v.Validate();d.SetData(0,new CameraDispersionGoo(v));}catch(Exception ex){d.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<CameraDispersionGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}
}
