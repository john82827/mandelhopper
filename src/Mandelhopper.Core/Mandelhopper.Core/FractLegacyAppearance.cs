// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Globalization;using System.IO;using System.Linq;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;
/// <summary>Pinned settings.cpp PreCompatibilityMaterials, Compatibility and
/// Compatibility2 for2.02..2.20. Source documents are never rewritten.</summary>
internal static class FractLegacyAppearance{
 internal static void Apply(FractDocument original,List<FractSceneParameter> values,List<FractCompatibilityChange> changes,List<FractMappingIssue> issues){
  var loaded=new List<FractSceneParameter>();var materials=new HashSet<string>(StringComparer.Ordinal);
  void Init(string prefix){foreach(var pair in new[]{("metallic","false"),("specular","1"),("specular_width","1")}){loaded.Add(new("main_parameters",prefix+pair.Item1,pair.Item2,"",0));changes.Add(new("main_parameters",prefix+pair.Item1,"Official pre2.15 material initialization before explicit entries","<init>",pair.Item2));}}
  foreach(var source in values){var p=source;
   if(original.FileVersion<2.19m&&p.Section=="main_parameters"){
    var obsolete=Regex.Match(p.Key,@"^(?:mat[1-9][0-9]*_)?(coloring_palette_size|coloring_random_seed|coloring_saturation)$");
    if(obsolete.Success){if(p.Expression.Length>0)issues.Add(new(p.Section,p.Key,"Scripted obsolete palette parameter retained, never evaluated."));changes.Add(new(p.Section,p.Key,"Official pre2.19 obsolete palette generator parameter skipped",p.Value,"<skip>"));continue;}
    var match=Regex.Match(p.Key,@"^(mat[1-9][0-9]*_)(surface_color_palette|luminosity_color_thesame|reflections_color_thesame|transparency_color_thesame)$");
    if(match.Success){string suffix=match.Groups[2].Value;string key=match.Groups[1].Value+(suffix switch{"surface_color_palette"=>"surface_color_gradient","luminosity_color_thesame"=>"luminosity_gradient_enable","reflections_color_thesame"=>"reflectance_gradient_enable",_=>"transparency_gradient_enable"});string value=p.Value;
     if(suffix=="surface_color_palette"){
      if(p.Expression.Length>0)issues.Add(new(p.Section,p.Key,"Scripted legacy palette is not evaluated."));
      var colors=p.Value.Split(' ');int count=colors.Length;if(colors[^1].Length<6)count--;
      if(count<1||colors.Take(count).Any(x=>!Regex.IsMatch(x,"^[0-9a-fA-F]{1,6}$")))throw new InvalidDataException("Legacy palette requires valid24-bit hexadecimal RGB integers (1..6digits).");
      value=string.Join(" ",Enumerable.Range(0,count).Select(i=>((int)(i*(1d/count)*10000)).ToString(CultureInfo.InvariantCulture)+" "+colors[i]));
     }
     p=p with{Key=key,Value=value};changes.Add(new(p.Section,key,"Official pre2.19 palette/gradient alias: "+source.Key,source.Value,value));
    }
   }
   var material=p.Section=="main_parameters"?Regex.Match(p.Key,@"^(mat[1-9][0-9]*_)"):null;
   if(material?.Success==true&&FractSchema.Spec(p.Section,p.Key) is not null&&materials.Add(material.Groups[1].Value)&&original.FileVersion<2.15m)Init(material.Groups[1].Value);
   loaded.Add(p);
  }
  values.Clear();values.AddRange(loaded);
  foreach(int id in FractLegacy202.PrimitiveMaterials(original,values,changes,issues))materials.Add("mat"+id+"_");
  FractAccess Access()=>new(new FractSceneModel(original,values,new(),new()).EffectiveDocument);
  void Set(string key,string value,string rule){string before=values.LastOrDefault(p=>p.Section=="main_parameters"&&p.Key==key)?.Value??FractSchema.Default("main_parameters",key)??"<absent>";values.Add(new("main_parameters",key,value,"",0));changes.Add(new("main_parameters",key,rule,before,value));}
  var a=Access();
  if(original.FileVersion<2.19m){
   // CheckIfMaterialsAreDefined creates a modern default material1 only when
   // missing; PreCompatibilityMaterials is applied only while loading entries.
   if(materials.Count==0||a.I("formula_material_id")==1&&!materials.Contains("mat1_"))materials.Add("mat1_");
   foreach(string p in materials.OrderBy(x=>x,StringComparer.Ordinal)){
    string gradient=a.R(p+"surface_color_gradient");var parts=gradient.Split(' ');int count=parts.Length/2;
    if(count<1||parts.Length%2!=0)throw new InvalidDataException("Legacy gradient normalization requires position/RGB pairs.");
    Set(p+"coloring_palette_offset",FractDocument.FormatNumber(a.D(p+"coloring_palette_offset")/count),"Official pre2.19 palette offset / color count");
    Set(p+"coloring_speed",FractDocument.FormatNumber(a.D(p+"coloring_speed")*10/count),"Official pre2.19 palette speed *10 / color count");
    foreach(string channel in new[]{"luminosity","reflectance","transparency"})if(a.B(p+channel+"_gradient_enable"))Set(p+channel+"_gradient",gradient,"Official pre2.19 enabled channel inherits surface gradient");
   }
  }
  if(original.FileVersion<2.20m&&a.I("delta_DE_method")==0)Set("delta_DE_function","0","Official pre2.20 preferred DE method resets final DE function to preferred");
  if(original.FileVersion<2.21m){
   double fov=a.D("fov");if(fov==53.13)fov=1;int projection=a.I("perspective_type");
   double degrees=projection switch{0=>Math.Atan(fov/2)*360/Math.PI,1 or 3=>fov*180,2=>fov*360,_=>throw new InvalidDataException("Unknown official legacy perspective type.")};
   Set("fov",FractDocument.FormatNumber(degrees),"Official pre2.21 lens-specific FOV to degrees (53.13 sentinel=1)");
  }
  issues.AddRange(a.Issues);
 }
}
