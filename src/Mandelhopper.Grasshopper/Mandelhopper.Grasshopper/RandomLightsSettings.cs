// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Drawing;using Grasshopper.Kernel;using Mandelhopper.Core;using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;
public sealed class RandomLightsSettings:MandelhopperComponent{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public RandomLightsSettings():base("Random Lights Settings","Random Lights","Official seeded surface-distance distribution. Connect R to Auxiliary Lights R, then Lighting Settings. Cached per scene geometry/seed; camera movement does not reposition lights.","Mandelhopper","03 Surface & Light"){}
 public override Guid ComponentGuid=>new("a0690000-a306-4f02-b22b-a06900000009");
 protected override void RegisterInputParams(GH_InputParamManager p){
  p.AddBooleanParameter("Enabled","E","Generate lights; default False.",GH_ParamAccess.item,false);p.AddIntegerParameter("Count","N","0..99999; default20. More lights increase shading and placement time.",GH_ParamAccess.item,20);p.AddIntegerParameter("Seed","S","0..99999; default1234.",GH_ParamAccess.item,1234);p.AddPointParameter("Center","C","Distribution center in scene coordinates; default origin.",GH_ParamAccess.item,Point3d.Origin);
  p.AddNumberParameter("Radius","R","Initial candidate radius; default3.",GH_ParamAccess.item,3);p.AddNumberParameter("Surface Distance","D","Positive maximum surface distance; default0.1. Official trial-radius expansion retained.",GH_ParamAccess.item,.1);p.AddNumberParameter("Intensity","I","Base intensity, distance squared compensation; default1.",GH_ParamAccess.item,1);p.AddNumberParameter("Size","Z","Light source size; default0.1.",GH_ParamAccess.item,.1);p.AddNumberParameter("Visibility","V","Source visibility; default1.",GH_ParamAccess.item,1);p.AddNumberParameter("Soft Shadow Cone","SC","Degrees0..1e10; default1.",GH_ParamAccess.item,1);
  p.AddBooleanParameter("Penetrating","P","Default True.",GH_ParamAccess.item,true);p.AddBooleanParameter("Cast Shadows","SH","Default True.",GH_ParamAccess.item,true);p.AddIntegerParameter("Coloring","M","0 Random,1 Single,2 Two,3 Distance; default0.",GH_ParamAccess.item,0);p.AddColourParameter("Color One","C1","Default white.",GH_ParamAccess.item,Color.White);p.AddColourParameter("Color Two","C2","Default white.",GH_ParamAccess.item,Color.White);
 
 
}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new AuxiliaryLightsParameter(),"Random Distribution","R","Connect to Auxiliary Lights R. Uses actual renderer FP32 scene DE, not a bounding proxy; no camera clipping during placement.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess d){try{EnumValueListBinder.Populate(Params.Input[12],new (string Name,int Value)[]{("Random",0),("Single",1),("Two",2),("Distance",3)});bool e=false,p=true,sh=true;int n=20,s=1234,m=0;double r=3,sd=.1,i=1,z=.1,v=1,sc=1;Point3d c=Point3d.Origin;Color c1=Color.White,c2=Color.White;if(!d.GetData(0,ref e)||!d.GetData(1,ref n)||!d.GetData(2,ref s)||!d.GetData(3,ref c)||!d.GetData(4,ref r)||!d.GetData(5,ref sd)||!d.GetData(6,ref i)||!d.GetData(7,ref z)||!d.GetData(8,ref v)||!d.GetData(9,ref sc)||!d.GetData(10,ref p)||!d.GetData(11,ref sh)||!d.GetData(12,ref m)||!d.GetData(13,ref c1)||!d.GetData(14,ref c2))return;Vector4d C(Color x)=>new(x.R/255d,x.G/255d,x.B/255d,1);var value=new AuxiliaryLightingControls(){RandomDistribution=new(e,n,s,new(c.X,c.Y,c.Z),r,sd,i,z,v,sc,p,sh,(RandomLightColoring)m,C(c1),C(c2))};value.Validate();d.SetData(0,new AuxiliaryLightsGoo(value));}catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}

 

 
}
