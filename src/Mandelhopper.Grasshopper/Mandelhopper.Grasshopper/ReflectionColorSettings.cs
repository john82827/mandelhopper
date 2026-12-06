// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Drawing;using Grasshopper.Kernel;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
public sealed class ReflectionColorSettings:MandelhopperComponent {
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public ReflectionColorSettings():base("Reflection Color","Reflection Color","Official reflections_color. White retains neutral reflections. Uses existing RGB reflection weights for environment and scene rays; an enabled reflection gradient takes precedence. Active reflectance Perlin with nonwhite tint remains explicitly unsupported.","Mandelhopper","03 Surface & Light"){}
 public override Guid ComponentGuid=>new("f3367a01-871d-4f5c-a177-4e2ba3360001");public override GH_Exposure Exposure=>GH_Exposure.tertiary;
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new MaterialParameter(),"Material","M","Optional authored material; overrides only the material in Preset P.",GH_ParamAccess.item);p[0].Optional=true;p.AddColourParameter("Reflection Color","C","Connect GH Colour/Swatch. RGB filter on reflection; surface color and reflectance amount remain separate. White is neutral.",GH_ParamAccess.item,Color.White);p.AddParameter(new CapturePresetParameter(),"Preset","P","Optional authored/imported Capture Preset. Other settings are preserved.",GH_ParamAccess.item);p[2].Optional=true;
 
}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new MaterialParameter(),"Material","M","Tinted material for Material/Preview/Capture.",GH_ParamAccess.item);p.AddParameter(new CapturePresetParameter(),"Preset","P","Adjusted source Preset; emitted only when P is connected.",GH_ParamAccess.item);}
 protected override void SolveInstance(IGH_DataAccess da){var m=new MaterialGoo();var p=new CapturePresetGoo();var color=Color.White;bool hasMaterial=da.GetData(0,ref m),hasPreset=da.GetData(2,ref p);if(!da.GetData(1,ref color))return;try{var result=(hasMaterial?m.Value:hasPreset?p.Value.Material??new():new MaterialControls()) with{ReflectionColor=new(color.R/255d,color.G/255d,color.B/255d,1)};result.Validate();da.SetData(0,new MaterialGoo(result));if(hasPreset)da.SetData(1,new CapturePresetGoo(p.Value with{Material=result}));Message="Reflection RGB";}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}

 

 
}
