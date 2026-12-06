// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;
/// <summary>Known, unscripted settings only; each exclusion follows an official feature gate.
/// Unknown keys and enabled unsupported features must continue to block.</summary>
internal static class FractInactiveSettings {
 internal static string? Note(FractAccess a,FractEntry e,decimal sourceVersion){
  if(e.Section!="main_parameters"||!string.IsNullOrWhiteSpace(e.Script)||FractSchema.Spec(e.Section,e.Key) is null)return null;
  string k=e.Key;
  // InitPrimitiveParams explicitly retains these two compatibility fields.
  // settings.cpp migrates them only through2.071; primitive.cpp thereafter
  // reads material_id, and rendering reads that material's controls instead.
  if(sourceVersion>2.071m&&Regex.IsMatch(k,"^primitive_[a-zA-Z0-9]+_[1-9][0-9]*_(color|reflection)$"))return "Official primitive color/reflection fields are legacy compatibility storage after2.071; active shading uses material_id and its Material Settings. Original legacy fields are retained without overriding that material.";

  var textureAmount=Regex.Match(k,"^(mat[1-9][0-9]*_)(color|luminosity|diffusion|roughness|reflectance|normal_map|displacement|transparency|transparency_alpha)_texture_(intensity|height|intensity_vol)$");
  if(textureAmount.Success&&!a.B(textureAmount.Groups[1].Value+"use_"+textureAmount.Groups[2].Value+"_texture"))return "Official material texture channel is disabled; its saved amount remains inactive and the original value is preserved.";

  var interior=Regex.Match(k,"^(mat[1-9][0-9]*_)(transparency_of_interior|transparency_interior_color)$");
  if(interior.Success){
   string p=interior.Groups[1].Value;
   if(a.D(p+"transparency_of_surface")==0&&!a.B(p+"subsurface_scattering")&&!a.B(p+"inside_coloring"))
    return "Official opaque material has no active interior coloring or subsurface scattering; saved interior values remain inactive.";
  }

  var normalFlag=Regex.Match(k,"^(mat[1-9][0-9]*_)normal_map_texture_(from_bumpmap|invert_green)$");
  if(normalFlag.Success&&!a.B(normalFlag.Groups[1].Value+"use_normal_map_texture"))return "Official normal-map texture is disabled; its saved bump/green conversion flags remain inactive.";

  // ray_recursion.cl, shader_surface_color.cl and PerlinNoiseForTransparencyColor
  // consult this palette only with transparencyGradientEnable. Retain the saved
  // palette without treating a disabled channel as an active shader requirement.
  var transparencyPalette=Regex.Match(k,"^(mat[1-9][0-9]*_)transparency_gradient$");
  if(transparencyPalette.Success&&!a.B(transparencyPalette.Groups[1].Value+"transparency_gradient_enable"))return "Official transparency gradient channel is disabled; its saved palette remains inactive and is preserved without changing material transmission.";

  if((k is "MC_denoiser_strength" or "MC_denoiser_preserve_geometry")&&!a.B("MC_denoiser_enable"))return "Official Monte Carlo denoiser is disabled; its known settings remain inactive.";
  if((k is "DOF_MC_CA_dispersion_gain" or "DOF_MC_CA_camera_dispersion")&&!a.B("DOF_MC_CA_enable"))return "Official Monte Carlo chromatic aberration is disabled; saved dispersion settings remain inactive.";
  if(k=="MC_fog_illumination"&&(!a.B("DOF_MC_global_illumination")||a.B("MC_global_illumination_volumetric")))return "Official fog GI is inactive when primary GI is disabled or GI volumetric integration is enabled.";
  if(k=="MC_global_illumination_volumetric"&&!a.B("DOF_MC_global_illumination"))return "Official primary MC GI is disabled; secondary-ray volume integration retained inactive.";
  if((k is "MC_GI_radiance_limit" or "MC_GI_use_reflectance")&&!a.B("DOF_MC_global_illumination"))return "Official Monte Carlo GI is disabled; its radiance/reflectance settings remain inactive.";
  if((k is "box_folding_limit" or "box_folding_value")&&!a.B("box_folding")||(k is "spherical_folding_inner" or "spherical_folding_outer")&&!a.B("spherical_folding"))return "Official common folding gate is disabled; saved fold parameters remain inactive.";
  if(k=="volumetric_light_DE_Factor"&&ValidVolumeFactor(e.Value)&&UsesSimpleGlow(a))return "Official OpenCL SIMPLE_GLOW is selected when no fog/cloud/fake/visible or volumetric light shader is active. That branch never reads volumetricLightDEFactor; retain it inactive. Active volume integration remains blocked until ported.";
  if(k=="deltade_relative_delta"&&!a.B("advanced_quality"))return "Official OpenCL uses the fixed0.1 relative Delta interval outside ADVANCED_QUALITY. Saved custom interval retained inactive.";
  if(k=="analityc_DE_mode")return "Pinned official2.34 registers this obsolete flag for file compatibility but rendering/nine_fractals.cpp selects DE from delta_DE_method, delta_DE_function and formula metadata. The old flag is retained without overriding that policy.";
  if((k is "limit_min" or "limit_max")&&!a.B("limits_enabled"))return "Official calculate_distance.cpp applies the clipping box only when limits_enabled is true; saved inactive bounds are retained. Nebula also reads these bounds only when limits are enabled.";
  var volumeLight=Regex.Match(k,"^light([1-9][0-9]*)_volumetric_visibility$");if(volumeLight.Success&&!a.B("light"+volumeLight.Groups[1].Value+"_volumetric"))return "Official shader_volumetric.cl multiplies volumetric_visibility only inside light->volumetric; disabled volumetric emission retains this value inactive, without changing surface illumination or visible light discs.";
  if(k.StartsWith("fake_lights_",StringComparison.Ordinal)&&k!="fake_lights_enabled"&&!a.B("fake_lights_enabled"))return "Official FAKE_LIGHTS/ShaderObject/VolumetricShader gate is disabled; orbit-trap lighting controls are retained inactive. No native light or coloring substitute is created.";
  var wave=Regex.Match(k,@"^(primitive_water_[1-9][0-9]*)_wave_from_objects_relative_amplitude$");if(wave.Success&&!a.B(wave.Groups[1].Value+"_wave_from_objects_enable"))return "Official object-coupled water waves are disabled; their relative amplitude remains inactive. Independent water waves use their separate amplitude.";
  var primitive=Regex.Match(k,"^(primitive_[a-zA-Z0-9]+_[1-9][0-9]*)_(.+)$");if(primitive.Success&&primitive.Groups[2].Value!="enabled"&&FractSchema.EditingSpec("main_parameters",k) is not null&&FractSchema.Spec("main_parameters",primitive.Groups[1].Value+"_enabled") is not null&&!a.B(primitive.Groups[1].Value+"_enabled"))return "Official primitive object is disabled; its known position/material/shape settings are retained inactive. Enabled unsupported primitives remain blocked.";
  if(k.StartsWith("random_lights_",StringComparison.Ordinal)&&k!="random_lights_group"&&!a.B("random_lights_group"))return "Official lights.cpp random-light generation group is disabled; generator settings are retained inactive. Existing explicitly defined lights still use their own settings.";
  var contour=Regex.Match(k,"^light([1-9][0-9]*)_contour_sharpness$");if(contour.Success&&a.I("light"+contour.Groups[1].Value+"_type")!=0)return "Official shader_background.cl uses contour sharpness only for directional lights; retained inactive for Point/Spot/Projection/Beam.";
  if(Regex.IsMatch(k,"^check_for_bailout_[1-9]$")&&(!a.B("hybrid_fractal_enable")||a.B("boolean_operators")||!a.B("fractal_enable_"+k[(k.LastIndexOf('_')+1)..])||a.I("formula_"+k[(k.LastIndexOf('_')+1)..])==0))return "Official nine_fractals.cpp applies the per-slot bailout override only to active Hybrid slots; single/Boolean and disabled/empty slot overrides are retained inactive.";
  if(k.StartsWith("nebula_",StringComparison.Ordinal)&&k!="nebula_mode"&&!a.B("nebula_mode"))return "Nebula mode is disabled; its separate orbit-density settings are retained inactive, not interpreted as ray-march settings.";
  var light=Regex.Match(k,"^light([1-9][0-9]*)_(.+)$");if(light.Success&&light.Groups[2].Value!="enabled"&&!a.B("light"+light.Groups[1].Value+"_enabled"))return "Official light is disabled; its known settings are retained inactive.";
  if((k is "DOF_samples" or "DOF_min_samples" or "DOF_max_noise" or "DOF_MC_global_illumination" or "MC_global_illumination_volumetric" or "MC_fog_illumination" or "DOF_MC_CA_enable" or "DOF_MC_CA_dispersion_gain" or "DOF_MC_CA_camera_dispersion" or "MC_soft_shadows_enable" or "MC_GI_radiance_limit" or "MC_GI_use_reflectance" or "MC_denoiser_enable" or "MC_denoiser_strength" or "MC_denoiser_preserve_geometry" or "MC_pixel_level_optimization")&&!a.B("DOF_monte_carlo"))return "Official Monte Carlo mode is disabled; its sampling/lighting/denoising settings are retained inactive. Native GI/denoising is not silently substituted.";
  return null;
 }
 // Mirrors opencl_engine_render_fractal.cpp anyVolumetricShaderUsed. Check the
 // normalized light set (including old-file light conversion), never file names.
 static bool ValidVolumeFactor(string value){try{double v=FractDocument.Number(value);return double.IsFinite(v)&&v>=1e-15&&v<=1e15;}catch(System.IO.InvalidDataException){return false;}}
 static bool UsesSimpleGlow(FractAccess target){
  // Inspect gates without consuming unsupported active features from the real
  // adapter. Only script diagnostics propagate; Used must remain independent.
  var a=new FractAccess(target.Document);try{
  if(a.B("basic_fog_enabled")||a.B("volumetric_fog_enabled")&&a.D("volumetric_fog_density")>0||a.B("iteration_fog_enable")||a.B("fake_lights_enabled")||a.B("clouds_enable")||a.B("random_lights_group"))return false;
  double allVisibility=a.D("all_lights_visibility");
  var lights=a.Document.Entries.Where(e=>e.Section=="main_parameters").Select(e=>Regex.Match(e.Key,"^light([1-9][0-9]*)_")).Where(m=>m.Success).Select(m=>m.Groups[1].Value).Append("1").Distinct();
  foreach(string text in lights){if(!int.TryParse(text,out int index)||FractSchema.Spec("main_parameters","light"+index+"_enabled") is null)return false;string p="light"+index+"_";if(a.B(p+"enabled")&&(a.B(p+"volumetric")||a.I(p+"type")!=0&&a.D(p+"visibility")*allVisibility>0))return false;}
  return true;
  }catch(Exception e) when(e is ArgumentException or FormatException or NotSupportedException or System.IO.InvalidDataException or OverflowException){return false;}
  finally{foreach(var issue in a.Issues)if(!target.Issues.Contains(issue))target.Issues.Add(issue);}
 }
}

