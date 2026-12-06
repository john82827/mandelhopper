// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;
/// <summary>Pinned settings.cpp Compatibility/Compatibility2 for2.02..2.071.
/// Source parameters remain byte-preserved in FractSceneModel.Original.</summary>
internal static class FractLegacy202{
 static readonly Dictionary<string,string> aliases=new(StringComparer.Ordinal){["shading"]="shading",["specular"]="specular",["reflect"]="reflectance",["transparency_of_surface"]="transparency_of_surface",["transparency_of_interior"]="transparency_of_interior",["transparency_index_of_refraction"]="transparency_index_of_refraction",["transparency_interior_color"]="transparency_interior_color",["fresnel_reflectance"]="fresnel_reflectance",["coloring_random_seed"]="coloring_random_seed",["coloring_saturation"]="coloring_saturation",["coloring_speed"]="coloring_speed",["coloring_palette_size"]="coloring_palette_size",["coloring_palette_offset"]="coloring_palette_offset",["fractal_color"]="use_colors_from_palette",["surface_color_palette"]="surface_color_palette",["fractal_coloring_algorithm"]="fractal_coloring_algorithm",["fractal_coloring_sphere_radius"]="fractal_coloring_sphere_radius",["fractal_coloring_line_direction"]="fractal_coloring_line_direction"};
 internal static void Rename(FractDocument original,List<FractSceneParameter> values,List<FractCompatibilityChange> changes,List<FractMappingIssue> issues){
  for(int i=0;i<values.Count;i++){var p=values[i];if(p.Section!="main_parameters")continue;string key=p.Key,value=p.Value;
   if(original.FileVersion<=2.04m&&key=="fractal_constant_factor"){
    if(p.Expression.Length>0){issues.Add(new(p.Section,key,"Scripted legacy scalar C multiplier is not evaluated."));continue;}
    double scalar=FractDocument.Number(value);value=FractDocument.FormatVector(new(scalar,scalar,scalar));
   }
   if(original.FileVersion<=2.06m&&key=="linear_DE_mode"){key="delta_DE_function";value="1";}
   if(original.FileVersion<=2.071m&&aliases.TryGetValue(key,out var mapped))key="mat1_"+mapped;
   if(key!=p.Key||value!=p.Value){values[i]=p with{Key=key,Value=value};changes.Add(new(p.Section,key,"Official <=2.071 compatibility: "+p.Key,p.Value,value));}
  }
 }
 internal static void EarlyPost(FractDocument original,List<FractSceneParameter> values,List<FractCompatibilityChange> changes,List<FractMappingIssue> issues){
  if(original.FileVersion>2.06m)return;var a=new FractAccess(new FractSceneModel(original,values,new(),new()).EffectiveDocument);
  if(a.I("delta_DE_function")!=1){string before=a.R("delta_DE_function");values.Add(new("main_parameters","delta_DE_function","2","",0));changes.Add(new("main_parameters","delta_DE_function","Official <=2.06 non-linear final DE becomes logarithmic",before,"2"));}
  for(int i=1;i<=4;i++){string section="fractal_"+i;string before=values.LastOrDefault(p=>p.Section==section&&p.Key=="IFS_rotation_enabled")?.Value??FractSchema.Default(section,"IFS_rotation_enabled")??"<absent>";values.Add(new(section,"IFS_rotation_enabled","true","",0));changes.Add(new(section,"IFS_rotation_enabled","Official <=2.06 first four IFS rotation flags enabled",before,"true"));}
  issues.AddRange(a.Issues);
 }
 // Called after PreCompatibilityMaterials loading, before legacy palette/FOV
 // conversion. These new primitive materials use InitMaterialParams defaults,
 // not the pre2.15 explicit-file material loading overrides.
 internal static int[] PrimitiveMaterials(FractDocument original,List<FractSceneParameter> values,List<FractCompatibilityChange> changes,List<FractMappingIssue> issues){
  if(original.FileVersion>2.071m)return Array.Empty<int>();
  var names=values.Where(p=>p.Section=="main_parameters").Select(p=>Regex.Match(p.Key,@"^(primitive_[a-zA-Z0-9]+_[1-9][0-9]*)_")).Where(m=>m.Success).Select(m=>m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
  var a=new FractAccess(new FractSceneModel(original,values,new(),new()).EffectiveDocument);var ids=new List<int>();
  void Set(string key,string value){string before=values.LastOrDefault(p=>p.Section=="main_parameters"&&p.Key==key)?.Value??FractSchema.Default("main_parameters",key)??"<absent>";values.Add(new("main_parameters",key,value,"",0));changes.Add(new("main_parameters",key,"Official <=2.071 loaded primitive gets an independent material",before,value));}
  for(int i=0;i<names.Length;i++){int id=i+2;string n=names[i],m="mat"+id+"_";ids.Add(id);Set(m+"is_defined","true");Set(m+"name",n);Set(m+"surface_color",FractDocument.FormatColor(a.C(n+"_color")));Set(m+"reflectance",FractDocument.FormatNumber(a.D(n+"_reflection")));Set(m+"use_colors_from_palette","false");
   foreach(string key in new[]{"fresnel_reflectance","transparency_index_of_refraction","transparency_of_surface","transparency_of_interior","transparency_interior_color","specular","shading"})Set(m+key,a.R("mat1_"+key));Set(n+"_material_id",id.ToString(System.Globalization.CultureInfo.InvariantCulture));
  }
  // They have been consumed into material values; keep the original fields only
  // in Original, not as false unhandled renderer inputs in the adapter view.
  foreach(string n in names)values.RemoveAll(p=>p.Section=="main_parameters"&&(p.Key==n+"_color"||p.Key==n+"_reflection"));
  issues.AddRange(a.Issues);return ids.ToArray();
 }
}
