// SPDX-License-Identifier: GPL-3.0-or-later
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Mandelhopper.OfficialCore;
public static class OfficialGpuSources
{
 static string Read(string name){using var stream=typeof(OfficialGpuSources).Assembly.GetManifestResourceStream(name)??throw new InvalidOperationException("Missing generated official core resource: "+name);using var reader=new StreamReader(stream);return reader.ReadToEnd();}
 static readonly JsonDocument registry=JsonDocument.Parse(Read("Mandelhopper.OfficialCore.Registry.json"));
 public static string Contract=>registry.RootElement.GetProperty("contract").GetString()!;
 public static string Upstream=>registry.RootElement.GetProperty("upstream").GetString()!;
 public static int[] FormulaIds=>registry.RootElement.GetProperty("formulas").EnumerateArray().Select(e=>e.GetProperty("id").GetInt32()).ToArray();
 public static string SourceKey(int id)=>CustomGpuFormula.TryGet(id,out var custom)?"custom/"+custom.Hash:Entry(id).GetProperty("sourceKey").GetString()!;
 public static string FormulaName(int id)=>CustomGpuFormula.TryGet(id,out var custom)?"Custom OpenCL "+custom.Hash[..8]:Entry(id).GetProperty("name").GetString()!;
 public static string[] ParameterDependencies(int id)=>CustomGpuFormula.TryGet(id,out _)?Array.Empty<string>():Entry(id).GetProperty("parameterDependencies").EnumerateArray().Select(e=>e.GetString()!).ToArray();
 public static string[] UnresolvedDependencies(int id)=>CustomGpuFormula.TryGet(id,out _)?Array.Empty<string>():Entry(id).GetProperty("unresolvedDependencies").EnumerateArray().Select(e=>e.GetString()!).ToArray();
 public static OfficialFormulaMetadata Metadata(int id){if(CustomGpuFormula.TryGet(id,out _))return Metadata(10000) with{Id=id};var e=Entry(id);var m=e.GetProperty("coreMetadata");return new(id,m.GetProperty("deType").GetInt32(),m.GetProperty("deFunction").GetInt32(),m.GetProperty("analyticFunction").GetInt32(),m.GetProperty("coloring").GetInt32(),m.GetProperty("constantPolicyValue").GetInt32(),e.GetProperty("defaultBailout").GetDouble());}
 public static string FormulaHash(int id)=>CustomGpuFormula.TryGet(id,out var custom)?custom.Hash:Entry(id).GetProperty("sha256").GetString()!;
 public static bool SupportsGpu(int id)=>CustomGpuFormula.TryGet(id,out _)||registry.RootElement.GetProperty("formulas").EnumerateArray().Any(e=>e.GetProperty("id").GetInt32()==id&&e.TryGetProperty("gpuSource",out _));
 static JsonElement Entry(int id)=>registry.RootElement.GetProperty("formulas").EnumerateArray().Single(f=>f.GetProperty("id").GetInt32()==id);
 public static string Build(IEnumerable<int> input,bool reuseAux=false)
 {
  int[] ids=input.Distinct().Order().ToArray();foreach(int id in ids)if(!SupportsGpu(id))throw new NotSupportedException("No precompiled official GPU source: "+id);
  string support=Read("Mandelhopper.OfficialCore.Gpu.Support.cl");
  var helperNames=Regex.Matches(support,@"\b(?:inline\s+)?(?:matrix33|REAL[234]?|float[234]?|void|int)\s+(\w+)\s*\(").Select(m=>m.Groups[1].Value).Distinct().ToArray();
  string Rename(string text){text=Regex.Replace(text,@"\bsFractalCl\b","MhOfficialFractalCl");text=Regex.Replace(text,@"\bmatrix33\b","MhOfficialMatrix33");foreach(string helper in helperNames)text=Regex.Replace(text,@"\b"+Regex.Escape(helper)+@"\b","mhoc_"+helper);return text;}
  if(reuseAux)support=Regex.Replace(support,@"typedef struct\s*\{[^{}]*\}\s*sExtendedAuxCl;","");
  var source=new System.Text.StringBuilder(Rename(support));source.AppendLine(Rename(Read("Mandelhopper.OfficialCore.Gpu.Distance.cl")));
  foreach(int id in ids){if(CustomGpuFormula.TryGet(id,out var custom)){source.AppendLine(Rename(custom.GpuCode()));continue;}string text=Read("Mandelhopper.OfficialCore.Gpu."+id+".cl");string function=Entry(id).GetProperty("gpuFunction").GetString()!;source.AppendLine(Rename(Regex.Replace(text,@"\b"+Regex.Escape(function)+@"\b","mhoc_formula_"+id)));}
  source.AppendLine("float4 mhoc_dispatch(float4 z,int id,__constant MhOfficialFractalCl*f,sExtendedAuxCl*a){switch(id){");
  foreach(int id in ids)source.AppendLine($"case {id}:return mhoc_formula_{id}(z,f,a);");
  source.AppendLine("default:return (float4)(NAN);}}");return source.ToString();
 }
}
