// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
public sealed class FogSamplingSettings : MandelhopperComponent {
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public FogSamplingSettings():base("Fog Sampling","Fog Sampling","Adjust volume lighting/occlusion sampling independently of fractal iterations and density integration. Preview has its own motion/settled choices; Capture keeps this explicit setting.","Mandelhopper","04 Scene & Settings"){}
 public override Guid ComponentGuid=>new("669765f7-ce22-4700-b72e-e4fead410f08");
 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new FogParameter(),"Fog","F","Optional authored Fog; when connected overrides only the source Preset's fog.",GH_ParamAccess.item);p[0].Optional=true;p.AddIntegerParameter("Lighting Sample Stride","S","1 = original full sampling; 2 = medium; 4/8 = coarser. Density/geometry functions retain source settings. May soften volume shadows; cached Fog GI uses an independent random stream.",GH_ParamAccess.item,1);p.AddParameter(new CapturePresetParameter(),"Preset","P","Optional imported or authored Capture Preset. All settings except Fog are retained.",GH_ParamAccess.item);p[2].Optional=true;}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new FogParameter(),"Fog","F","Fog with explicit lighting quality. Connect to Fog or Capture Preset.",GH_ParamAccess.item);p.AddParameter(new CapturePresetParameter(),"Preset","P","Source Preset with the Fog sampling setting; only emitted when Preset P is connected. Preview: select Use Source Settings in its Fog Sampling menu to follow this value.",GH_ParamAccess.item);}
 protected override void SolveInstance(IGH_DataAccess da){var fog=new FogGoo();var preset=new CapturePresetGoo();int stride=1;bool hasFog=da.GetData(0,ref fog),hasPreset=da.GetData(2,ref preset);if(!da.GetData(1,ref stride))return;try{var result=(hasFog?fog.Value:hasPreset?preset.Value.Fog??FogControls.Default:FogControls.Default) with{LightingSampleStride=stride};result.Validate();da.SetData(0,new FogGoo(result));if(hasPreset)da.SetData(1,new CapturePresetGoo(preset.Value with{Fog=result}));}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
}

