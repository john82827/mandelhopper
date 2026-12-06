// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Grasshopper.Kernel;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
public sealed class ViewNearClipSettings:MandelhopperComponent {
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public ViewNearClipSettings():base("View Near Clip","View Near Clip","Official view_distance_min measured from the render camera, independent of Rhino's automatic frustum near plane. Preview follows the current viewport camera; Capture uses its selected camera.","Mandelhopper","04 Scene & Settings"){}
 public override Guid ComponentGuid=>new("f3407a01-871d-4f5c-a177-4e2ba3400002");public override GH_Exposure Exposure=>GH_Exposure.quinary;
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new CapturePresetParameter(),"Preset","P","Existing authored/imported Preset; all other settings retained.",GH_ParamAccess.item);p[0].Optional=true;p.AddBooleanParameter("Enabled","E","False passes the existing Preset unchanged.",GH_ParamAccess.item,false);p.AddNumberParameter("Minimum Distance","D","World distance from render camera;1e-15..1e15, default0.1. Values near zero retain an effectively open near view.",GH_ParamAccess.item,.1);}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new CapturePresetParameter(),"Preset","P","Connect to Preview/Capture.",GH_ParamAccess.item);p.AddParameter(new RenderControlsParameter(),"March","M","Alternative explicit March settings output.",GH_ParamAccess.item);}
 protected override void SolveInstance(IGH_DataAccess da){var p=new CapturePresetGoo();var preset=da.GetData(0,ref p)?p.Value:new CapturePreset();bool enabled=false;double d=.1;if(!da.GetData(1,ref enabled)||!da.GetData(2,ref d))return;try{var march=preset.March??new RenderControls();if(enabled&&(d<1e-15||d>1e15))throw new ArgumentException("View Minimum Distance requires1e-15..1e15.");if(enabled)march=march with{Precision=(march.Precision??new()) with{MinimumViewDistance=d}};march.Validate();da.SetData(0,new CapturePresetGoo(enabled?preset with{March=march}:preset));da.SetData(1,new RenderControlsGoo(march));Message=enabled?"Camera distance":"Pass through";}catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}
}
