// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Globalization;using System.Linq;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;
/// <summary>Source-backed settings.cpp Compatibility/Compatibility2, 2.21..2.24.
/// Only the canonical adapter view changes; the interchange document remains untouched.</summary>
internal static class FractLegacyLights{
 static readonly Dictionary<string,string> main=new(StringComparer.Ordinal){
  ["main_light_intensity"]="light1_intensity",["main_light_visibility"]="light1_visibility",
  ["main_light_visibility_size"]="light1_size",["main_light_contour_sharpness"]="light1_contour_sharpness",
  ["main_light_alpha"]="light1_alpha",["main_light_beta"]="light1_beta",["main_light_colour"]="light1_color",
  ["penetrating_lights"]="light1_penetrating",["shadows_enabled"]="light1_cast_shadows",
  ["shadows_cone_angle"]="light1_soft_shadow_cone",["main_light_enable"]="light1_enabled",
  ["main_light_position_relative"]="light1_relative_position",["main_light_volumetric_intensity"]="light1_volumetric_visibility",
  ["main_light_volumetric_enabled"]="light1_volumetric",["aux_light_visibility_size"]="light2_size",["aux_light_visibility"]="light2_visibility"};
 internal static void Apply(FractDocument original,List<FractSceneParameter> values,List<FractCompatibilityChange> changes,List<FractMappingIssue> issues){
  for(int i=0;i<values.Count;i++){
   var p=values[i];if(p.Section!="main_parameters")continue;string? key=main.GetValueOrDefault(p.Key);
   var match=Regex.Match(p.Key,@"^aux_light_(intensity|position|enabled|colour|volumetric_intensity|volumetric_enabled)(?:_([0-9]+))?$");
   // Official settings.cpp uses split.last().toInt(): a missing numeric
   // suffix becomes0, so this legacy spelling addresses light1, not light2.
   int index=0;bool validIndex=!match.Groups[2].Success||int.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out index);
   if(match.Success&&validIndex&&index<int.MaxValue){string suffix=match.Groups[1].Value switch{"colour"=>"color","volumetric_intensity"=>"volumetric_visibility","volumetric_enabled"=>"volumetric",_=>match.Groups[1].Value};key="light"+(index+1)+"_"+suffix;}
   if(key is null)continue;values[i]=p with{Key=key};changes.Add(new(p.Section,key,"Official pre2.25 light parameter rename: "+p.Key,p.Value,p.Value));
  }
  FractAccess Access()=>new(new FractSceneModel(original,values,new(),new()).EffectiveDocument);
  void Set(string key,string value,string rule){string before=values.LastOrDefault(p=>p.Section=="main_parameters"&&p.Key==key)?.Value??FractSchema.Default("main_parameters",key)??"<absent>";values.Add(new("main_parameters",key,value,"",0));changes.Add(new("main_parameters",key,rule,before,value));}
  bool Exists(int i)=>values.Any(p=>p.Section=="main_parameters"&&p.Key.StartsWith("light"+i+"_",StringComparison.Ordinal)&&FractSchema.Spec(p.Section,p.Key) is not null);
  var defined=Enumerable.Range(1,5).Where(Exists).ToHashSet();var a=Access();
  try{
   if(defined.Contains(1))Set("light1_rotation",FractDocument.FormatVector(new(a.D("light1_alpha"),a.D("light1_beta"),0)),"Official pre2.25 alpha/beta to light rotation");
   else Set("light1_enabled","true","Official pre2.25 missing main-light container initialization");
   Set("light1_is_defined","true","Official pre2.25 main-light container initialization");
   if(defined.Contains(2))for(int i=3;i<=5;i++)if(defined.Contains(i)){
    Set("light"+i+"_visibility",a.R("light2_visibility"),"Official pre2.25 auxiliary visibility inheritance");
    Set("light"+i+"_size",a.R("light2_size"),"Official pre2.25 auxiliary size inheritance");
   }
   a.Issues.ForEach(issues.Add);a=Access();
   for(int i=2;i<=5;i++)if(defined.Contains(i)){
    string p="light"+i+"_";double intensity=a.D(p+"intensity"),size=a.D(p+"size");
    if(intensity!=FractDocument.Number(FractSchema.Default("main_parameters",p+"intensity")!))intensity/=4;
    if(size!=FractDocument.Number(FractSchema.Default("main_parameters",p+"size")!))size*=2;
    Set(p+"intensity",FractDocument.FormatNumber(intensity),"Official pre2.25 non-default auxiliary intensity /4");
    Set(p+"size",FractDocument.FormatNumber(size),"Official pre2.25 non-default auxiliary size x2");
    if(a.B(p+"volumetric")){
     if(intensity<=0)issues.Add(new("main_parameters",p+"intensity","Official legacy volumetric correction needs positive intensity as divisor."));
     else Set(p+"volumetric_visibility",FractDocument.FormatNumber(a.D(p+"volumetric_visibility")/intensity),"Official pre2.25 volumetric visibility / corrected intensity");
    }
    Set(p+"penetrating",a.R("light1_penetrating"),"Official pre2.25 auxiliary penetrating inheritance");
    Set(p+"cast_shadows",a.R("light1_cast_shadows"),"Official pre2.25 auxiliary shadow inheritance");
   }
   if(a.B("random_lights_group")){
    int n=a.I("random_lights_number");if(n<0)issues.Add(new("main_parameters","random_lights_group","Official pre2.25 random-light conversion requires a nonnegative count."));
    else{
     Set("random_lights_intensity",FractDocument.FormatNumber(a.D("random_lights_intensity")/(n/4+4)),"Official pre2.25 random-light integer-count intensity correction");var corrected=Access();
     // parameters.cpp Get<double> returns0 for an absent light2 container;
     // cOneParameter::Set then applies the declared random_lights_size bounds.
     // Preserve that official fallback instead of borrowing a new light default.
     double size=defined.Contains(2)?corrected.D("light2_size")*(Math.Sqrt(n)/4):0;var spec=FractSchema.Spec("main_parameters","random_lights_size")!;
     if(spec.Minimum is null||spec.Maximum is null)throw new NotSupportedException("Pinned random-light size bounds are missing.");
     size=Math.Clamp(size,FractDocument.Number(spec.Minimum),FractDocument.Number(spec.Maximum));
     Set("random_lights_size",FractDocument.FormatNumber(size),defined.Contains(2)?"Official pre2.25 random-light size correction and parameter bounds":"Official missing light2 Get<double>=0 followed by random_lights_size parameter bounds");issues.AddRange(corrected.Issues);
    }
   }
  }catch(Exception e) when(e is ArgumentException or System.IO.InvalidDataException or NotSupportedException or OverflowException){issues.Add(new("main_parameters","legacy_lights","Invalid official legacy light conversion: "+e.Message));}
  issues.AddRange(a.Issues);
 }
}
