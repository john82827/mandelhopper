// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Text.Json;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;
public sealed record FractParameterChoice(string Name,string Value);
public sealed record FractParameterSpec(string? Default,string Cpp,string[] Options,string Kind,string StorageClass="paramStandard",string? ValueType=null,string? Minimum=null,string? Maximum=null,string? MinimumCpp=null,string? MaximumCpp=null,FractParameterChoice[]? Choices=null);
public sealed record FractFormulaSpec(string Name,string SourceKey,double? DefaultBailout,bool? AddConstant,string Source,string Sha256,string? ConstantPolicy=null);
public static class FractSchema{
 sealed record Data(string UpstreamCommit,string Sha256,Dictionary<string,Dictionary<string,FractParameterSpec>> Groups,Dictionary<string,Dictionary<string,string>> LightOverrides,Dictionary<string,FractFormulaSpec> Formulas,Dictionary<string,Dictionary<string,FractParameterSpec>>? PrimitiveGroups=null);
 static readonly Data data=Load();static Data Load(){using var resource=typeof(FractSchema).Assembly.GetManifestResourceStream("Mandelhopper.Mandelbulber234Parameters.json")??throw new InvalidOperationException("Missing pinned .fract parameter declarations.");return JsonSerializer.Deserialize<Data>(resource,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Invalid pinned .fract schema.");}
 public static string UpstreamCommit=>data.UpstreamCommit;public static string SourceHash=>data.Sha256;
 public static FractParameterSpec? Spec(string section,string key){string group=section=="main_parameters"?"main":Regex.IsMatch(section,"^fractal_[1-9]$")?"fractal":"";string? light=null;
  if(group=="main"){var material=Regex.Match(key,"^mat([1-9][0-9]*)_(.+)$");if(material.Success){group="material";key=material.Groups[2].Value;}else{var m=Regex.Match(key,"^light([1-9][0-9]*)_(.+)$");if(m.Success){group="light";light=m.Groups[1].Value;key=m.Groups[2].Value;}else{var p=Regex.Match(key,"^primitive_([a-zA-Z0-9]+)_([0-9]+)_(.+)$");if(p.Success){if(data.PrimitiveGroups is{} pg&&pg.TryGetValue(p.Groups[1].Value.ToLowerInvariant(),out var shape)){string pk=p.Groups[3].Value;return shape.TryGetValue(pk,out var specific)?specific:pg["common"].GetValueOrDefault(pk);}group="primitive";key=p.Groups[3].Value;}}}}
  if(!data.Groups.TryGetValue(group,out var parameters)||!parameters.TryGetValue(key,out var spec))return null;
  if(light is not null){var defaults=data.LightOverrides.TryGetValue(light,out var values)?values:data.LightOverrides["0"];if(defaults.TryGetValue(key,out var value))return spec with{Default=value,Kind=key is "position" or "target" or "rotation"?"vector":key=="color"?"color":key=="intensity"?"number":key is "enabled" or "relative_position"?"boolean":spec.Kind,ValueType=key is "position" or "target" or "rotation"?"vector3":key=="color"?"color":key=="intensity"?"float":key is "enabled" or "relative_position"?"boolean":spec.ValueType};if(key=="name")return spec with{Default="Light #"+light};}
  return spec;
 }
 public static FractFormulaSpec? Formula(int id)=>data.Formulas.TryGetValue(id.ToString(System.Globalization.CultureInfo.InvariantCulture),out var formula)?formula:null;
 internal static string[] GroupKeys(string group)=>data.Groups.TryGetValue(group,out var p)?p.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray():Array.Empty<string>();
 internal static string[] PrimitiveKeys(string shape)=>data.PrimitiveGroups is{} groups&&groups.TryGetValue(shape.ToLowerInvariant(),out var specific)?groups["common"].Keys.Concat(specific.Keys).Distinct(StringComparer.Ordinal).ToArray():Array.Empty<string>();
 internal static FractParameterSpec? EditingSpec(string section,string key)
 {
  var primitive=section=="main_parameters"?Regex.Match(key,"^primitive_([a-zA-Z0-9]+)_[0-9]+_(.+)$"):null;
  if(primitive?.Success!=true)return Spec(section,key);
  if(data.PrimitiveGroups is not{} groups||!groups.TryGetValue(primitive.Groups[1].Value.ToLowerInvariant(),out var specific))return null;
  return specific.TryGetValue(primitive.Groups[2].Value,out var item)?item:groups["common"].GetValueOrDefault(primitive.Groups[2].Value);
 }
 internal static FractParameterChoice[] FormulaChoices()=>new[]{new FractParameterChoice("None","0")}.Concat(data.Formulas.OrderBy(x=>int.Parse(x.Key,System.Globalization.CultureInfo.InvariantCulture)).Select(x=>new FractParameterChoice(x.Value.Name,x.Key))).DistinctBy(x=>x.Value).ToArray();
 public static string? Default(string section,string key)=>Spec(section,key)?.Default;
 public static bool IsDefault(FractEntry entry){var spec=Spec(entry.Section,entry.Key);if(spec?.Default is not{} original||!string.IsNullOrWhiteSpace(entry.Script))return false;string value=entry.Value.Trim();try{return spec.Kind switch{"boolean"=>FractDocument.Boolean(value)==FractDocument.Boolean(original),"number"=>FractDocument.Number(value)==FractDocument.Number(original),"vector"=>value.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(FractDocument.Number).SequenceEqual(original.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(FractDocument.Number)),"color"=>FractDocument.Color(value)==FractDocument.Color(original),"enum"=>value==original||int.TryParse(value,out int n)&&n>=0&&n<spec.Options.Length&&spec.Options[n]==original,_=>value==original};}catch(InvalidDataException){return false;}}
}
