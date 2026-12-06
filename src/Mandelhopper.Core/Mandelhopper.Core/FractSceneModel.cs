// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Collections.ObjectModel;using System.Globalization;using System.Linq;using System.Text;
namespace Mandelhopper.Core;
public sealed record FractSceneParameter(string Section,string Key,string Value,string Expression,int SourceLine);
public sealed record FractCompatibilityChange(string Section,string Key,string Rule,string Before,string After);
/// <summary>Canonical scene parameters, separate from the byte-preserved interchange document.
/// EffectiveDocument is a private adapter view, never the source for lossless Export.</summary>
public sealed class FractSceneModel{
 public FractDocument Original{get;}public decimal SourceVersion=>Original.FileVersion;public decimal TargetVersion=>2.34m;
 public IReadOnlyList<FractSceneParameter> Parameters{get;}public IReadOnlyList<FractCompatibilityChange> Changes{get;}public IReadOnlyList<FractMappingIssue> Issues{get;}
 public bool VersionSupported=>!Issues.Any(x=>x.Blocking);public string UpstreamCommit=>FractSchema.UpstreamCommit;
 internal FractDocument EffectiveDocument{get;}
 internal FractSceneModel(FractDocument original,List<FractSceneParameter> parameters,List<FractCompatibilityChange> changes,List<FractMappingIssue> issues){Original=original;Parameters=parameters.AsReadOnly();Changes=changes.AsReadOnly();Issues=issues.AsReadOnly();var text=new StringBuilder(FractScenes.Header);string section="main_parameters";foreach(var p in parameters){if(section!=p.Section){text.Append('[').Append(p.Section).Append("]\n");section=p.Section;}text.Append(p.Key).Append(' ').Append(p.Value).Append(';');if(p.Expression.Length>0)text.Append(p.Expression).Append(';');text.Append('\n');}EffectiveDocument=new(text.ToString(),original.SourcePath);}
}
/// <summary>Official settings.cpp Compatibility / Compatibility2 boundary.
/// Validated band:2.02..2.34. Older branches need their actual light,
/// palette, FOV, primitive and material migrations, not just a header rewrite.</summary>
public static class FractCompatibility{
 public static FractSceneModel Normalize(FractDocument original){if(original is null)throw new ArgumentNullException(nameof(original));var parameters=original.Entries.Select(e=>new FractSceneParameter(e.Section,e.Key,e.Value,e.Script,e.Line)).ToList();var changes=new List<FractCompatibilityChange>();var issues=new List<FractMappingIssue>();
  if(original.FileVersion<2.02m||original.FileVersion>2.34m){issues.Add(new("main_parameters","version",$"Compatibility validates2.02..2.34. Source{original.FileVersion.ToString(CultureInfo.InvariantCulture)} needs unported official version rules; original document remains byte-preserved."));}
  else{try{
   if(original.FileVersion<=2.071m)FractLegacy202.Rename(original,parameters,changes,issues);
   if(original.FileVersion<=2.12m)FractLegacy208.Apply(original,parameters,changes,issues);
   if(original.FileVersion<=2.06m)FractLegacy202.EarlyPost(original,parameters,changes,issues);
   if(original.FileVersion<2.21m)FractLegacyAppearance.Apply(original,parameters,changes,issues);
   if(original.FileVersion<2.25m)FractLegacyLights.Apply(original,parameters,changes,issues);
   if(original.FileVersion<2.22m)for(int i=1;i<=9;i++){
    string section="fractal_"+i;var edge=parameters.LastOrDefault(p=>p.Section==section&&p.Key=="IFS_edge");if(edge is null)continue;
    try{if(!string.IsNullOrWhiteSpace(edge.Expression)){issues.Add(new(section,edge.Key,"Scripted legacy IFS edge is not evaluated."));continue;}if(FractDocument.Vector(edge.Value).Length>0){parameters.Add(new(section,"IFS_edge_enabled","true","",0));changes.Add(new(section,"IFS_edge_enabled","Official pre2.22 nonzero IFS edge enables folding","<default>","true"));}}
    catch(System.IO.InvalidDataException e){issues.Add(new(section,edge.Key,e.Message));}
   }
   // Official Compatibility (line1296) and Compatibility2 (line1533).
   if(original.FileVersion<2.28m){
    for(int at=0;at<parameters.Count;at++){
     var old=parameters[at];if(old.Section!="main_parameters"||old.Key!="random_lights_one_color_enable")continue;
     if(!string.IsNullOrWhiteSpace(old.Expression))issues.Add(new(old.Section,old.Key,"Scripted legacy coloring choice is not evaluated."));
     else{string value=FractDocument.Boolean(old.Value)?"single":"random";parameters[at]=new(old.Section,"random_lights_coloring_type",value,"",old.SourceLine);changes.Add(new(old.Section,"random_lights_coloring_type","Official pre2.28 random light coloring compatibility",old.Value,value));}
    }
    var legacy=new FractAccess(new FractSceneModel(original,parameters,new(),new()).EffectiveDocument);
    bool light1Exists=parameters.Any(e=>e.Section=="main_parameters"&&e.Key.StartsWith("light1_",StringComparison.Ordinal)&&FractSchema.Spec(e.Section,e.Key) is not null);
    if(light1Exists&&legacy.B("iteration_fog_enable")){
     double boost=legacy.D("iteration_fog_brightness_boost");
     if(boost<=0)issues.Add(new("main_parameters","iteration_fog_brightness_boost","Official pre2.28 light correction divides by this value; positive finite boost required."));
     else{double before=legacy.D("light1_intensity"),after=before/boost;if(!double.IsFinite(after))issues.Add(new("main_parameters","light1_intensity","Nonfinite result of official legacy brightness conversion."));else{string value=FractDocument.FormatNumber(after);parameters.Add(new("main_parameters","light1_intensity",value,"",0));changes.Add(new("main_parameters","light1_intensity","Official pre2.28 iteration fog brightness correction",FractDocument.FormatNumber(before),value));}}
    }
    issues.AddRange(legacy.Issues);
   }
   // settings.cpp Compatibility2: before2.29, Boolean slots inherit global N.
   var access=new FractAccess(original);if(original.FileVersion<2.29m&&access.B("boolean_operators")){
    var sourceN=original.Find("main_parameters","N");if(sourceN is not null&&!string.IsNullOrWhiteSpace(sourceN.Script))issues.Add(new("main_parameters","N","Scripted iteration count cannot be evaluated during compatibility conversion."));
    else{string n=access.I("N").ToString(CultureInfo.InvariantCulture);for(int i=1;i<=9;i++){string key="formula_maxiter_"+i;string before=parameters.LastOrDefault(p=>p.Section=="main_parameters"&&p.Key==key)?.Value??"<default>";parameters.Add(new("main_parameters",key,n,"",sourceN?.Line??0));changes.Add(new("main_parameters",key,"settings.cpp Compatibility2: fileVersion<2.29 Boolean maxiter inherits N",before,n));}}
   }
   issues.Add(new("compatibility","version",$"Canonical scene model: source{original.FileVersion.ToString(CultureInfo.InvariantCulture)} →2.34; official settings.cpp rules for the validated2.02..2.34 band. Original text/encoding/assets/animation remain unchanged.",false));
  }catch(Exception e) when(e is ArgumentException or System.IO.InvalidDataException or NotSupportedException or OverflowException){issues.Add(new("compatibility","parameters","Invalid official compatibility input: "+e.Message));}}
  foreach(var change in changes)issues.Add(new(change.Section,change.Key,change.Rule+"; "+change.Before+" → "+change.After,false));return new(original,parameters,changes,issues);
 }
 internal static string? MetadataNote(FractEntry entry){if(!string.IsNullOrWhiteSpace(entry.Script))return null;string k=entry.Key;
  if(entry.Section=="main_parameters"&&k is "aux_light_place_behind" or "aux_light_manual_placement_dist")return "manipulations.cpp uses this only for interactive clickPlaceLight placement. The selected static scene uses its stored light position; placement UI metadata is preserved.";
  if(entry.Section=="main_parameters"&&k is "voxel_custom_limit_enabled" or "voxel_limit_min" or "voxel_limit_max" or "voxel_max_iter" or "voxel_samples_x" or "voxel_samples_y" or "voxel_samples_z" or "voxel_image_path")return "headless.cpp voxel export settings retained as metadata. The selected surface render uses N and the scene limits, not the separate voxel-export grid or iteration count. Native voxel-export conversion is not implied.";
  if(entry.Section=="main_parameters"&&System.Text.RegularExpressions.Regex.IsMatch(k,@"^animsound_(midfreq|bandwidth|additionfactor|multfactor|negative|pitchmode|decayfilter|smoothfilter|binaryfilter|decaystrength|smoothstrength|binarythresh|binarylength|sounddelay|enable|soundfile)_(main_|fractal[0-8]_)[A-Za-z0-9_]+$"))return "audio_track_collection.cpp/animation_frames.cpp audio channel configuration retained as animation metadata. It is applied when interpolating an animation frame, not to the selected static main-parameter scene. Audio-driven animation and sound-file loading are not implied.";
  if(entry.Section=="main_parameters"&&k=="flight_add_speeds"){if(entry.Value.Trim() is not ("true" or "false" or "1" or "0"))return null;return "Official animation_flight.cpp uses this Boolean only when starting a new flight recording to select velocity channels. Original recording metadata is retained; it does not alter the selected static camera or render. Flight animation conversion is not implied.";}
  if(entry.Section=="main_parameters"&&k is "flight_speed" or "flight_speed_control" or "flight_movement_speed_vector" or "flight_rotation_speed_vector")return "Flight navigation velocity/mode retained as metadata; animation_flight.cpp consumes it for flight recording/resume, not the selected static scene's explicit camera/target/top. Flight animation conversion is not implied.";
  if(entry.Section=="main_parameters"&&k is "flight_first_to_render" or "flight_last_to_render" or "keyframe_first_to_render" or "keyframe_last_to_render")return "Animation export range retained; not an input to the selected static scene.";
  if(entry.Section=="main_parameters"&&k=="image_proportion")return "UI aspect preset retained; actual framing uses image_width/image_height.";
  if(entry.Section=="main_parameters"&&k=="keyframe_collision_thresh")return "animation_keyframes.cpp uses this only for animation collision validation; the selected static camera/scene is unchanged. Original check threshold is retained, not interpreted as a ray-march threshold.";
  if(entry.Section=="main_parameters"&&k=="frames_per_keyframe")return "Animation interpolation timing retained; it does not change the already selected static main-parameter scene. Animation conversion is not implied.";
  if(entry.Section=="main_parameters"&&k is "anim_keyframe_dir" or "anim_flight_dir")return "Animation output directory retained as metadata; static scene import does not read, create or write this output folder.";
  if(entry.Section=="main_parameters"&&System.Text.RegularExpressions.Regex.IsMatch(k,"^(mat|light)[1-9][0-9]*_is_defined$"))return "Parameter-container existence marker retained; active formula material references and light enabled flags determine rendering.";
  if(entry.Section=="main_parameters"&&System.Text.RegularExpressions.Regex.IsMatch(k,"^mat[1-9][0-9]*_name$"))return "Material display name retained as metadata; material ID selects the rendering parameters.";
  return null;
 }
}
