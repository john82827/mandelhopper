// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;
/// <summary>Pinned settings.cpp Compatibility and Compatibility2 for2.08..2.12.
/// Runs before existing legacy appearance/light conversion. Source bytes unchanged.</summary>
internal static class FractLegacy208{
 internal static void Apply(FractDocument original,List<FractSceneParameter> values,List<FractCompatibilityChange> changes,List<FractMappingIssue> issues){
  for(int i=0;i<values.Count;i++){
   var p=values[i];string key=p.Key,value=p.Value;
   if(original.FileVersion<2.09m&&key=="delta_DE_function"){
    if(p.Expression.Length>0){issues.Add(new(p.Section,key,"Scripted legacy DE selection is not evaluated."));continue;}
    value=value switch{"0"=>"2","2"=>"0",_=>value};
   }
   if(original.FileVersion<2.12m)key=key.Replace("gpu_","opencl_",StringComparison.Ordinal);
   if(original.FileVersion<2.13m&&key.Contains("primitive_water",StringComparison.Ordinal))key=key.Replace("amplitude","relative_amplitude",StringComparison.Ordinal);
   if(key!=p.Key||value!=p.Value){values[i]=p with{Key=key,Value=value};changes.Add(new(p.Section,key,"Official pre2.13 parameter compatibility: "+p.Key,p.Value,value));}
  }
  FractAccess Access()=>new(new FractSceneModel(original,values,new(),new()).EffectiveDocument);
  void Set(string key,string value,string rule){string before=values.LastOrDefault(p=>p.Section=="main_parameters"&&p.Key==key)?.Value??FractSchema.Default("main_parameters",key)??"<absent>";values.Add(new("main_parameters",key,value,"",0));changes.Add(new("main_parameters",key,rule,before,value));}
  var a=Access();if(a.B("iteration_fog_enable"))Set("iteration_fog_brightness_boost","100","Official <=2.12 iteration fog brightness initialization");
  // settings.cpp listOfLoadedPrimitives includes disabled but explicitly loaded objects.
  var waters=values.Where(p=>p.Section=="main_parameters").Select(p=>Regex.Match(p.Key,@"^(primitive_water_[1-9][0-9]*)_")).Where(m=>m.Success).Select(m=>m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
  foreach(string prefix in waters){double amplitude=a.D(prefix+"_relative_amplitude"),length=a.D(prefix+"_length");if(length==0||!double.IsFinite(amplitude/length))issues.Add(new("main_parameters",prefix+"_length","Official legacy water amplitude conversion requires finite nonzero length."));else Set(prefix+"_relative_amplitude",FractDocument.FormatNumber(amplitude/length),"Official <=2.12 water amplitude / wavelength");}
  issues.AddRange(a.Issues);
 }
}
