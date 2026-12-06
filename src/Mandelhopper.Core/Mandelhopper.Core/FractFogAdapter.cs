// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Common pinned fractparams.cpp fog/cloud fields mapped to existing controls.</summary>
internal static class FractFogAdapter{
 internal static FogControls Read(FractAccess a)=>new(
  new(a.B("basic_fog_enabled"),a.D("basic_fog_visibility"),a.C("basic_fog_color"),a.B("basic_fog_cast_shadows")),
  new(a.B("volumetric_fog_enabled"),a.D("volumetric_fog_density"),a.C("fog_color_1"),a.C("fog_color_2"),a.C("fog_color_3"),a.D("volumetric_fog_colour_1_distance"),a.D("volumetric_fog_colour_2_distance"),a.D("volumetric_fog_distance_factor"),a.D("volumetric_fog_distance_from_surface"),a.B("distance_fog_shadows")),
  new(a.B("iteration_fog_enable"),a.D("iteration_fog_opacity"),a.D("iteration_fog_opacity_trim"),a.D("iteration_fog_opacity_trim_high"),a.D("iteration_fog_color_1_maxiter"),a.D("iteration_fog_color_2_maxiter"),a.C("iteration_fog_color_1"),a.C("iteration_fog_color_2"),a.C("iteration_fog_color_3"),a.D("iteration_fog_brightness_boost"),a.B("iteration_fog_shadows")),
  new(new(a.B("clouds_enable"),a.I("clouds_noise_iterations"),a.I("clouds_random_seed"),a.D("clouds_opacity"),a.D("clouds_density"),a.D("clouds_period"),a.V("clouds_speed"),a.I("frame_no"),a.B("clouds_sharp_edges"),a.D("clouds_sharpness")),
   new(a.B("clouds_plane_shape"),a.D("clouds_height"),a.V("clouds_center"),a.V("clouds_rotation"),a.B("clouds_distance_mode"),a.D("clouds_distance"),a.D("clouds_distance_layer"),a.D("clouds_detail_accuracy"),a.D("clouds_DE_approaching"),a.D("clouds_DE_multiplier")),
   new(a.C("clouds_color"),a.D("clouds_ambient_light"),a.B("clouds_cast_shadows"))),
  new(a.D("rayleigh_scattering_blue"),a.D("rayleigh_scattering_red"))){VolumetricStepFactor=a.D("volumetric_light_DE_Factor"),CloudsLightsBoost=a.D("clouds_lights_boost")};
 internal static void Write(FogControls fog,Action<string,object> set,Action<string,string> reject){
  void Bind(object data,string prefix,params string[] pairs){foreach(string pair in pairs){var p=pair.Split(':');var property=data.GetType().GetProperty(p[1])??throw new ArgumentException("Missing fog property "+pair);set(prefix+p[0],property.GetValue(data)??throw new ArgumentException("Null fog property "+pair));}}
  Bind(fog.EffectiveIteration,"iteration_fog_","enable:Enabled","opacity:Opacity","opacity_trim:Trim","opacity_trim_high:TrimHigh","color_1_maxiter:Color1MaxIterations","color_2_maxiter:Color2MaxIterations","color_1:EffectiveColor1","color_2:EffectiveColor2","color_3:EffectiveColor3","brightness_boost:BrightnessBoost","shadows:CastShadows");
  set("volumetric_light_DE_Factor",fog.VolumetricStepFactor);set("clouds_lights_boost",fog.CloudsLightsBoost);
  var c=fog.EffectiveClouds;
  Bind(c.EffectiveField,"clouds_","enable:Enabled","noise_iterations:Octaves","random_seed:Seed","opacity:Opacity","density:Density","period:Period","speed:EffectiveSpeed","sharp_edges:SharpEdges","sharpness:Sharpness");set("frame_no",c.EffectiveField.Frame);
  Bind(c.EffectiveVolume,"clouds_","plane_shape:PlaneShape","height:Height","center:EffectiveCenter","rotation:EffectiveRotationDegrees","distance_mode:DistanceMode","distance:Distance","distance_layer:DistanceLayer","detail_accuracy:DetailAccuracy","DE_approaching:DEApproaching","DE_multiplier:DEMultiplier");
  Bind(c.EffectiveLighting,"clouds_","color:EffectiveColor","ambient_light:AmbientLight","cast_shadows:CastShadows");
  Bind(fog.EffectiveScattering,"rayleigh_scattering_","blue:Blue","red:Red");
  if(c.EffectiveLighting.ShadowStepScale!=1||c.EffectiveLighting.ShadowMaxSteps!=0)reject("clouds_shadow_budget","Native cloud shadow budgets have no official file equivalent.");
 }
}
