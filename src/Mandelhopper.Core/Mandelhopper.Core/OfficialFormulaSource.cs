// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Orbit;
using Mandelhopper.OfficialCore;
namespace Mandelhopper.Core;
/// <summary>The authoring entry point shares the exact compiler used by .fract.
/// Parameters are official names/values, not a second recipe implementation.</summary>
public static class OfficialFormulaSource
{
 public static OrbitRecipe CreateCustom(string code,IReadOnlyDictionary<string,string>? parameters=null,bool? addConstant=null){
  var custom=CustomGpuFormula.Register(code);var meta=OfficialGpuSources.Metadata(custom.Id);var doc=new FractDocument(FractScenes.Header).Set("fractal_1","formula_code",CustomGpuFormula.Encode(code));if(parameters is not null)foreach(var pair in parameters){if(FractSchema.Spec("fractal_1",pair.Key) is null||pair.Key=="formula_code")throw new ArgumentException("Unknown/non-data official parameter: "+pair.Key);doc=doc.Set("fractal_1",pair.Key,pair.Value);}var access=new FractAccess(doc);var slot=new FractSlot(1,10000,"Custom OpenCL",true,1,1,0,int.MaxValue,false,new(),new(1,1,1,1),0,addConstant??false,meta.Bailout,1);var field=FractOfficialSource.Read(access,slot,new(){AddConstant=false,Bailout=meta.Bailout})??throw new NotSupportedException("Custom formula source unavailable.");var node=(OrbitProgramFieldNode)field.Root;return new("Custom OpenCL "+custom.Hash[..8],node.Program,node.Distance,node.Color,meta.Bailout,"Original custom GPU code and native parameters; official custom DE contract. CPU formula evaluation is not substituted.");
 }
 public static OrbitRecipe Create(int formulaId,IReadOnlyDictionary<string,string>? parameters=null,bool? addConstant=null){
  if(!OfficialGpuSources.SupportsGpu(formulaId))throw new NotSupportedException("Select a precompiled official formula/Transform; None/custom code are not executable source entries.");
  var metadata=OfficialGpuSources.Metadata(formulaId);var doc=new FractDocument(FractScenes.Header);
  if(parameters is not null)foreach(var pair in parameters){if(FractSchema.Spec("fractal_1",pair.Key) is null||pair.Key=="formula_code")throw new ArgumentException("Unknown/non-data official parameter: "+pair.Key);doc=doc.Set("fractal_1",pair.Key,pair.Value);}
  var access=new FractAccess(doc);bool c=addConstant??metadata.ConstantPolicy==0;
  var slot=new FractSlot(1,formulaId,OfficialGpuSources.FormulaName(formulaId),true,1,1,0,int.MaxValue,false,new(),new(1,1,1,1),0,c,metadata.Bailout,1);
  var field=FractOfficialSource.Read(access,slot,new(){AddConstant=false,Bailout=metadata.Bailout})??throw new NotSupportedException("Official source unavailable.");
  if(access.Issues.Any(i=>i.Blocking))throw new ArgumentException(string.Join("; ",access.Issues.Where(i=>i.Blocking).Select(i=>i.Key+": "+i.Message)));
  var node=(OrbitProgramFieldNode)field.Root;return new(OfficialGpuSources.FormulaName(formulaId),node.Program,node.Distance,node.Color,metadata.Bailout,"Pinned official source and parameter preprocessing; shared .fract and GH compiler.");
 }
}
