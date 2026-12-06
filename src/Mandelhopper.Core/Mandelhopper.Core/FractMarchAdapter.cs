// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
internal static class FractMarchAdapter{
 static readonly string[] AdvancedKeys={"detail_size_min","detail_size_max","abs_min_marching_step","abs_max_marching_step","rel_min_marching_step","rel_max_marching_step"};
 internal static RayMarchPrecisionControls? Read(FractAccess a){
  bool fixedThreshold=a.B("constant_DE_threshold"),advanced=a.B("advanced_quality");double minimum=a.D("view_distance_min");if(minimum<1e-15||minimum>1e15)throw new ArgumentException("Official view_distance_min requires1e-15..1e15.");
  double threshold=(fixedThreshold||advanced)?a.D("DE_thresh"):.01;
  if(!advanced){foreach(var key in AdvancedKeys){var e=a.Document.Find("main_parameters",key);if(e is not null&&string.IsNullOrWhiteSpace(e.Script)){a.Used.Add((e.Section,key));a.Issues.Add(new(e.Section,key,"Official ADVANCED_QUALITY is disabled; value retained inactive.",false));}}}
  var value=new RayMarchPrecisionControls(fixedThreshold,threshold,advanced,advanced?a.D(AdvancedKeys[0]):1e-12,advanced?a.D(AdvancedKeys[1]):1,advanced?a.D(AdvancedKeys[2]):1e-15,advanced?a.D(AdvancedKeys[3]):3,advanced?a.D(AdvancedKeys[4]):.01,advanced?a.D(AdvancedKeys[5]):1e4){OfficialThreshold=fixedThreshold||advanced||a.D("DE_thresh")==.01?0:a.D("DE_thresh"),MinimumViewDistance=minimum>1e-15?minimum:0};value.Validate();return fixedThreshold||advanced||minimum>1e-15||value.OfficialThreshold>0?value:null;
 }
 internal static void Write(RayMarchPrecisionControls? p,Action<string,object> set){if(p is null)return;p.Validate();set("view_distance_min",p.MinimumViewDistance==0?1e-15:p.MinimumViewDistance);set("constant_DE_threshold",p.ConstantThreshold);set("DE_thresh",p.OfficialThreshold>0?p.OfficialThreshold:p.Threshold);set("advanced_quality",p.Advanced);set("detail_size_min",p.DetailMinimum);set("detail_size_max",p.DetailMaximum);set("abs_min_marching_step",p.AbsoluteMinimumStep);set("abs_max_marching_step",p.AbsoluteMaximumStep);set("rel_min_marching_step",p.RelativeMinimumStep);set("rel_max_marching_step",p.RelativeMaximumStep);}
}
