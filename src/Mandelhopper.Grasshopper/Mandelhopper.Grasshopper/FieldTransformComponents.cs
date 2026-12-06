// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;

internal static class FieldPlacement {
 public static FieldAffine Affine(Transform t){
  if(!t.IsValid||t.M30!=0||t.M31!=0||t.M32!=0||t.M33!=1)throw new ArgumentException("Use an invertible affine Transform; projective transforms are unsupported.");
  var a=new FieldAffine(t.M00,t.M01,t.M02,t.M03,t.M10,t.M11,t.M12,t.M13,t.M20,t.M21,t.M22,t.M23);a.Validate();return a;
 }
 /// <summary>原版補丁：剛體變換寫 fractal_position／rotation；單一公式的等比縮放改用單欄原版 Boolean 模式。</summary>
 public static FieldGraph Official(FieldGraph input,FieldGraph placed){
  var wrapped=OfficialFieldPatches.Wrap(input,placed,OfficialParameterOwnership.ScenePlacement,p=>OfficialFieldPatches.ScenePlacement(p,placed));
  if(wrapped.OfficialPatch is {Expressible:false}&&OfficialPatchGuard.ComputeOptional(OfficialParameterOwnership.Boolean,()=>OfficialBooleanPatches.Scaled(input,placed)) is {Expressible:true} scaled)wrapped=wrapped.WithOfficialPatch(scaled);
  return wrapped;
 }
}
public sealed class FieldTransformComponent:MandelhopperComponent {
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public FieldTransformComponent():base("Field Transform","Field Xform","Transform a complete Field in scene space. Connect native GH Move / Rotate / Scale / Orient transforms; lists use normal GH data matching. Internal fractal iteration stays unchanged. Unequal scale, reflection and shear use conservative distance bounds.","Mandelhopper",global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field){}
 public override Guid ComponentGuid=>new("fc6a5506-7ccf-4d5a-adbc-9c85d1d98125");
 public override GH_Exposure Exposure=>GH_Exposure.quinary;
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new FieldParameter(),"Field","F","Complete source Field.",GH_ParamAccess.item);p.AddTransformParameter("Transform","X","Local-to-scene affine Transform; identity when unconnected. Lists make independent copies. No baked mesh is needed.",GH_ParamAccess.item);p[1].Optional=true;}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new FieldParameter(),"Field","F","Placed Field. Feed lists into Field Join to render every copy together.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess da){var f=new FieldGoo();var x=Transform.Identity;if(!da.GetData(0,ref f))return;da.GetData(1,ref x);try{var placed=FieldTransformNode.Apply(f.Value,FieldPlacement.Affine(x));da.SetData(0,new FieldGoo(FieldPlacement.Official(f.Value,placed)));}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
}
public sealed class FieldPlaceComponent:MandelhopperComponent {
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;
 public FieldPlaceComponent():base("Field Place","Field Place","Place an entire Field using a target Plane, local XYZ Euler angles in degrees and scale. Rotation order X then Y then Z, followed by the target Plane. Output X can also be reused by native GH geometry.","Mandelhopper",global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field){}
 public override Guid ComponentGuid=>new("b4c00505-e29b-43a2-b602-a2077c675125");
 public override GH_Exposure Exposure=>GH_Exposure.quinary;// 0.3.77-beta.20：仍有用途（場景擺放、多複本），重新顯示
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new FieldParameter(),"Field","F","Complete source Field; local origin is (0,0,0).",GH_ParamAccess.item);p.AddPlaneParameter("Plane","P","Target frame; its origin moves the field, axes set its orientation. Plane lists create copies.",GH_ParamAccess.item,Plane.WorldXY);p.AddVectorParameter("Rotation Degrees","R","Local XYZ Euler angles in DEGREES, X then Y then Z.",GH_ParamAccess.item,Vector3d.Zero);p.AddVectorParameter("Scale","S","Local XYZ scale; (1,1,1) unchanged. Equal values preserve exact DE scaling; unequal/mirrored scale uses a conservative bound. No zero axes.",GH_ParamAccess.item,new Vector3d(1,1,1));}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new FieldParameter(),"Field","F","Placed Field.",GH_ParamAccess.item);p.AddTransformParameter("Transform","X","Combined local-to-scene affine Transform.",GH_ParamAccess.item);}
 protected override void SolveInstance(IGH_DataAccess da){var f=new FieldGoo();var p=Plane.WorldXY;var r=Vector3d.Zero;var s=new Vector3d(1,1,1);if(!da.GetData(0,ref f)||!da.GetData(1,ref p)||!da.GetData(2,ref r)||!da.GetData(3,ref s))return;
  try{if(!p.IsValid||!r.IsValid||!s.IsValid)throw new ArgumentException("Valid Plane, angles and scale required.");double a=Math.PI/180;var x=Transform.PlaneToPlane(Plane.WorldXY,p)*Transform.Rotation(r.Z*a,Vector3d.ZAxis,Point3d.Origin)*Transform.Rotation(r.Y*a,Vector3d.YAxis,Point3d.Origin)*Transform.Rotation(r.X*a,Vector3d.XAxis,Point3d.Origin)*Transform.Scale(Plane.WorldXY,s.X,s.Y,s.Z);var result=FieldTransformNode.Apply(f.Value,FieldPlacement.Affine(x));da.SetData(0,new FieldGoo(FieldPlacement.Official(f.Value,result)));da.SetData(1,x);}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
}
public sealed class FieldJoinComponent:MandelhopperComponent {
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;
 public FieldJoinComponent():base("Field Join","Field Join","Combine a list of placed Fields into one scene by balanced Union. Reuses existing Field Boolean distance composition; this is scene assembly, not an iteration Hybrid. Overlapping copies remain individually editable.","Mandelhopper",global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field){}
 public override Guid ComponentGuid=>new("6c595732-41a1-47e9-a760-fb69b1364125");
 public override GH_Exposure Exposure=>GH_Exposure.quinary;// 0.3.77-beta.20：仍有用途（場景擺放、多複本），重新顯示
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new FieldParameter(),"Fields","F","Placed Field list, one branch per scene. Expanded graph maximum 64 nodes / shared GPU budget.",GH_ParamAccess.list);p.AddBooleanParameter("Smooth","S","Smooth Union instead of exact minimum distance.",GH_ParamAccess.item,false);p.AddNumberParameter("Blend Distance","D","Positive blend distance in scene units when Smooth=True.",GH_ParamAccess.item,.1);}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new FieldParameter(),"Field","F","Combined scene Field, ready for Preview / Capture / Field Volume.",GH_ParamAccess.item);p.AddTextParameter("Info","I","Number of copies and expanded nodes; no rendering is triggered.",GH_ParamAccess.item);}
 protected override void SolveInstance(IGH_DataAccess da){var fields=new List<FieldGoo>();bool smooth=false;double distance=.1;if(!da.GetDataList(0,fields)||!da.GetData(1,ref smooth)||!da.GetData(2,ref distance))return;
  try{if(fields.Count==0||fields.Count>64)throw new ArgumentException("Supply 1..64 Fields within the 64-node scene budget.");
   FieldGraph Join(int first,int count){if(count==1){fields[first].Value.Validate();return fields[first].Value;}int left=count/2;return FieldGraphComposer.Boolean(Join(first,left),Join(first+left,count-left),CsgOperation.Union,smooth,distance);}
   // 平滑聯集與合併順序有關：依原版 Boolean 模式逐欄位依序合併（不平滑時順序無關，維持平衡合併以縮短 GPU 運算深度）
   FieldGraph Sequential(){var acc=fields[0].Value;acc.Validate();for(int i=1;i<fields.Count;i++){fields[i].Value.Validate();acc=FieldGraphComposer.Boolean(acc,fields[i].Value,CsgOperation.Union,smooth,distance);}return acc;}
   var result=smooth?Sequential():Join(0,fields.Count);result.Validate();
   // 原版 kernel：依序（左巢狀）聯集成原版 Boolean 模式的欄位 1..n；不平滑時與平衡聯集相同，平滑時 2 個以上順序不同
   if(fields.Count>1&&OfficialPatchGuard.ComputeOptional(OfficialParameterOwnership.Boolean,()=>{
     var acc=fields[0].Value;
     for(int i=1;i<fields.Count;i++){var b=fields[i].Value;var p=OfficialBooleanPatches.Combine(acc,b,CsgOperation.Union,smooth,distance,false);if(p is null)return null;acc=FieldGraphComposer.Boolean(acc,b,CsgOperation.Union,smooth,distance).WithOfficialPatch(p);if(!p.Expressible)return p;}
     return acc.OfficialPatch;}) is {} joined)result=result.WithOfficialPatch(joined);
   da.SetData(0,new FieldGoo(result));da.SetData(1,$"{fields.Count} Fields; {result.Root.PostOrder().Count} nodes. Scene assembly; source orbit unchanged.");
  }catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
}
