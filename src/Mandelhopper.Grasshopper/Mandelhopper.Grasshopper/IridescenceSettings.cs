// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Grasshopper.Kernel;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
public sealed class IridescenceGoo:TextureSettingsGoo<IridescenceControls>{public IridescenceGoo():base(new()){}public IridescenceGoo(IridescenceControls v):base(v){}public override string ToString()=>"Iridescence";public override string TypeName=>"Iridescence";public override string TypeDescription=>"Official distance-based thin-film specular and reflection color.";protected override void Validate(IridescenceControls v)=>v.Validate();protected override TextureSettingsGoo<IridescenceControls> Copy(IridescenceControls v)=>new IridescenceGoo(v);}
public sealed class IridescenceParameter:HiddenTextureParameter<IridescenceGoo>{public IridescenceParameter():base(new("Iridescence","IR","Official iridescence material controls.","Mandelhopper","03 Surface & Light"),new Guid("a0690000-a306-4f02-b22b-a06900000001")){}public override Guid ComponentGuid=>new("a0690000-a306-4f02-b22b-a06900000001");}
public sealed class IridescenceSettings:MandelhopperComponent{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public IridescenceSettings():base("Iridescence Settings","Iridescence","Official view-dependent thin-film color for specular highlights and reflected rays. Connect to Material Settings IR.","Mandelhopper","03 Surface & Light"){}
 public override Guid ComponentGuid=>new("a0690000-a306-4f02-b22b-a06900000002");
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddBooleanParameter("Enabled","E","Enable official iridescence; default False.",GH_ParamAccess.item,false);p.AddNumberParameter("Intensity","I","Saturation strength,1e-10..1e15; default1.",GH_ParamAccess.item,1);p.AddNumberParameter("Subsurface Thickness","Th","Official thickness multiplier,1e-10..1e15; default1.",GH_ParamAccess.item,1);}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new IridescenceParameter(),"Iridescence","IR","Connect to Material Settings IR.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess d){try{bool e=false;double i=1,t=1;if(!d.GetData(0,ref e)||!d.GetData(1,ref i)||!d.GetData(2,ref t))return;var v=new IridescenceControls(e,i,t);v.Validate();d.SetData(0,new IridescenceGoo(v));}catch(Exception ex){d.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<IridescenceGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}
}
