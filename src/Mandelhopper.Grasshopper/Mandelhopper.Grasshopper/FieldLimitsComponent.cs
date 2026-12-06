// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Grasshopper.Kernel;using Mandelhopper.Core;using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;
public sealed class FieldLimitsComponent:MandelhopperComponent {
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public FieldLimitsComponent():base("Field Limits","Field Limits","Official complete-scene bounding limits. Outside the detail band, return the L-infinity box distance before evaluating the fractal. Apply after scene transforms and Boolean assembly.","Mandelhopper",global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field){}
 public override Guid ComponentGuid=>new("f3357a01-871d-4f5c-a177-4e2ba3350001");public override GH_Exposure Exposure=>GH_Exposure.quinary;
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new FieldParameter(),"Field","F","Complete scene Field, including any placement/Boolean composition.",GH_ParamAccess.item);p.AddBooleanParameter("Enabled","E","False passes source unchanged.",GH_ParamAccess.item,false);p.AddPointParameter("Minimum","Min","World XYZ minimum. Native GH point inputs supported.",GH_ParamAccess.item,new Point3d(-1,-1,-1));p.AddPointParameter("Maximum","Max","World XYZ maximum, at or above minimum on each axis (flat bounds allowed).",GH_ParamAccess.item,new Point3d(1,1,1));}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new FieldParameter(),"Field","F","Bounded complete scene for Preview/Capture/Fract Build.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess da){var f=new FieldGoo();bool e=false;var lo=new Point3d(-1,-1,-1);var hi=new Point3d(1,1,1);if(!da.GetData(0,ref f)||!da.GetData(1,ref e)||!da.GetData(2,ref lo)||!da.GetData(3,ref hi))return;try{var value=e?OfficialFieldPatches.Wrap(f.Value,FieldLimitNode.Apply(f.Value,new(lo.X,lo.Y,lo.Z),new(hi.X,hi.Y,hi.Z)),OfficialParameterOwnership.SceneLimits,p=>OfficialFieldPatches.SceneLimits(p,new(lo.X,lo.Y,lo.Z,0),new(hi.X,hi.Y,hi.Z,0))):f.Value;value.Validate();da.SetData(0,new FieldGoo(value));Message=e?"Scene limits":"Pass through";}catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}
}
