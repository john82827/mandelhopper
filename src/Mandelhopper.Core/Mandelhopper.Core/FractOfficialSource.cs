// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Orbit;
using Mandelhopper.OfficialCore;
namespace Mandelhopper.Core;
internal static class FractOfficialSource
{
 static readonly ConcurrentDictionary<int,OfficialFormulaMetadata> metadata=new();
 internal static OfficialFormulaMetadata Metadata(int id)=>metadata.GetOrAdd(id,OfficialGpuSources.Metadata);
 internal static DistanceProfile Profile(int analytic)=>analytic switch{1=>DistanceProfile.Linear,2=>DistanceProfile.Logarithmic,3=>DistanceProfile.Ifs,4=>DistanceProfile.PseudoKleinian,5=>DistanceProfile.JosKleinian,6 or 7=>DistanceProfile.Custom,0=>DistanceProfile.Linear,_=>throw new NotSupportedException("Undefined official DE function.")};
 // An absent analytic derivative is not an absent distance function. Delta
 // formulas use their declared output function; transforms use 99 (withoutDE).
 internal static DistanceProfile SourceProfile(OfficialFormulaMetadata meta)=>meta.DeType==1&&meta.AnalyticFunction==0?meta.DeFunction switch{1=>DistanceProfile.Linear,2=>DistanceProfile.Logarithmic,3=>DistanceProfile.PseudoKleinian,4=>DistanceProfile.JosKleinian,5 or 6=>DistanceProfile.Custom,_=>throw new NotSupportedException("Delta source has no declared distance function.")}:Profile(meta.AnalyticFunction);
 internal static FieldGraph? Read(FractAccess access,FractSlot slot,IterationSettings iteration)
 {
  string? customCode=null;int runtimeId=slot.FormulaId;if(slot.FormulaId==10000){customCode=CustomGpuFormula.Decode(access.R("formula_code","fractal_"+slot.Index));runtimeId=CustomGpuFormula.Register(customCode).Id;}
  if(!OfficialGpuSources.SupportsGpu(runtimeId)){access.Unsupported("formula_"+slot.Index,"No precompiled official GPU entry. Empty slots are not surfaces; external custom code requires an explicit compiler. Original document preserved.");return null;}
  if(OfficialGpuSources.Upstream!=FractSchema.UpstreamCommit)throw new InvalidOperationException("Official parameter schema/core source revision mismatch.");
  string section="fractal_"+slot.Index;var values=new List<OfficialParameterValue>();var source=new Dictionary<string,string>(StringComparer.Ordinal);
  // This is parameter-container decoding, not a per-formula bridge. The official
  // sFractal constructor and its RecalculateFractalParams do all semantic work.
  foreach(string key in FractSchema.GroupKeys("fractal")){
   var spec=FractSchema.Spec(section,key)!;
   if(spec.Default is null){if(key=="formula_code"){access.Used.Add((section,key));if(access.Document.Find(section,key) is not null)access.Issues.Add(new(section,key,customCode is null?"External code retained; not used by this precompiled formula.":"Original custom OpenCL source retained and bound by content hash; GPU compiler validates the program.",false));}continue;}
   switch(spec.Kind){
    case "boolean":values.Add(new(key,access.B(key,section)?1:0));break;
    case "number":values.Add(new(key,spec.ValueType=="integer"?access.I(key,section):access.D(key,section)));break;
    case "enum":values.Add(new(key,access.I(key,section)));break;
    case "vector":var v=access.V(key,section);values.Add(new(key,v.X,v.Y,v.Z,v.W));break;
    default:continue;
   }
   source[key]=access.R(key,section);
  }
  using var core=new OfficialCoreContext(values);var meta=Metadata(runtimeId);if(customCode is not null)source["formula_code"]=access.R("formula_code",section);
  var program=new OrbitProgram().Append(new OfficialKernelStep(runtimeId,core.PackOpenClParameters(),meta.AnalyticFunction,meta.DeType,OfficialGpuSources.FormulaHash(runtimeId),SourceParameters:source,OfficialDeFunction:meta.DeFunction,CoreContract:OfficialGpuSources.Contract){CustomCode=customCode});
  if(slot.AddConstant)program=program.Append(new CPixelStep(new(1,1,1,1)));
  var color=meta.Coloring==1?OrbitColorProfile.ABox:meta.Coloring==2?OrbitColorProfile.Ifs:OrbitColorProfile.Default;
  var field=new FieldGraph(new OrbitProgramFieldNode(program,iteration with{AddConstant=false},SourceProfile(meta),color));field.Validate();
  access.Issues.Add(new(section,"official-core",$"Official source {slot.FormulaId}: shared parameter constructor/preprocessing, generated GPU body and full auxiliary state; no recipe-specific bridge.",false));return field;
 }
}
