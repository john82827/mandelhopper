// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Orbit;
using Mandelhopper.OfficialCore;
namespace Mandelhopper.Core;
internal static class OfficialNativeExport
{
 internal static bool Write(FieldGraph field,Action<string,string,object> set,Action<string,string> reject){
  if(field.Root is not OrbitProgramFieldNode node||!node.Program.Steps.Any(s=>s is OfficialKernelStep))return false;
  var slots=new List<(NineHybridDescriptorStep Slot,OfficialKernelStep Source,bool Add)>();
  bool nine=NineHybridCode.IsNine(node.Program);var header=nine?(NineHybridHeaderStep)node.Program.Steps[0]:null;
  var descriptors=nine?node.Program.Steps.Skip(1).Take(9).Cast<NineHybridDescriptorStep>().ToArray():new[]{new NineHybridDescriptorStep(0,Julia:node.Iteration.Julia,Constant:new(node.Iteration.JuliaConstant.X,node.Iteration.JuliaConstant.Y,node.Iteration.JuliaConstant.Z,node.Iteration.JuliaConstant.W),Multiplier:new(node.Iteration.ConstantMultiplier.X,node.Iteration.ConstantMultiplier.Y,node.Iteration.ConstantMultiplier.Z,node.Iteration.ConstantMultiplier.W))};
  var bodies=new Dictionary<int,List<OrbitStep>>();int current=nine?-1:0;if(!nine)bodies[0]=new();
  foreach(var step in node.Program.Steps.Skip(nine?10:0)){
   if(step is NineHybridBeginStep begin){current=begin.Slot;bodies[current]=new();}
   else if(step is NineHybridEndStep)current=-1;
   else if(current>=0)bodies[current].Add(step);
  }
  foreach(var descriptor in descriptors){if(!descriptor.Enabled||!bodies.TryGetValue(descriptor.Slot,out var body)||body.Count==0)continue;
   var sources=body.OfType<OfficialKernelStep>().ToArray();var additions=body.OfType<CPixelStep>().ToArray();
   if(sources.Length!=1||additions.Length>1||body.Any(s=>s is not (OfficialKernelStep or CPixelStep))||body[0] is not OfficialKernelStep||body.Any(s=>!s.Window.Enabled||s.Window.Start!=0||s.Window.Stop<node.Iteration.MaximumIterations)||additions.Any(c=>c.Multiplier!=new Vec4(1,1,1,1))){reject("field","An official slot must contain one source and its optional unit outer C; arbitrary edited Step graphs require their own explicit serialization.");return true;}
   var source=sources[0];if(source.CustomCode is not null&&CustomGpuFormula.Register(source.CustomCode).Id!=source.FormulaId){reject("formula_code","Serialized custom source identity differs from its code.");return true;}if(source.CoreContract!=OfficialGpuSources.Contract||source.SourceParameters is null||source.SourceHash!=OfficialGpuSources.FormulaHash(source.FormulaId)){reject("field","Original named official parameters/source revision are required to export this bound GPU block.");return true;}
   slots.Add((descriptor,source,additions.Length==1));
  }
  if(slots.Count==0){reject("field","No active official source remains.");return true;}
  var first=slots[0];var constant=first.Slot.Constant??new Vec4();var multiplier=first.Slot.Multiplier??new Vec4(1,1,1,1);
  if(slots.Any(s=>s.Slot.Julia!=first.Slot.Julia||(s.Slot.Constant??new Vec4())!=constant||(s.Slot.Multiplier??new Vec4(1,1,1,1))!=multiplier)){reject("julia_c","Official Hybrid uses global Julia/C; per-slot native constant policies differ.");return true;}
  if(constant.W!=0||multiplier.W!=1){reject("julia_c","Official global Julia/constant vectors are XYZ; native W values cannot be discarded.");return true;}
  bool hybrid=header?.OfficialHybrid==true||node.LinearDeOffset!=0||slots.Count>1||first.Slot.Start!=0||first.Slot.Stop<node.Iteration.MaximumIterations-1||header?.RepeatFrom>0||node.OfficialOutputFunction!=0&&node.OfficialOutputFunction!=first.Source.AnalyticFunction;
  void Main(string k,object v)=>set("main_parameters",k,v);
  Main("hybrid_fractal_enable",hybrid);if(node.SeedRepeat is{} periods)Main("repeat",periods);if(node.LinearDeOffset!=0)Main("linear_DE_offset",node.LinearDeOffset);Main("N",node.Iteration.MaximumIterations);// use_default_bailout: the import resolves it to each formula's default (max over Hybrid slots);
  // write it back when the native bailout is exactly that value, so the official file keeps its form.
  var defaultBailouts=slots.Select(s=>s.Source.CustomCode is null?FractSchema.Formula(s.Source.FormulaId)?.DefaultBailout:null).ToArray();
  bool defaultBailout=defaultBailouts.All(b=>b is not null)&&defaultBailouts.Max()==node.Iteration.Bailout;
  Main("use_default_bailout",defaultBailout);Main("bailout",node.Iteration.Bailout);Main("julia_mode",first.Slot.Julia);Main("julia_c",new Vector4d(constant.X,constant.Y,constant.Z));Main("fractal_constant_factor",new Vector4d(multiplier.X,multiplier.Y,multiplier.Z));Main("initial_waxis",node.Iteration.InitialW);
  if(header?.DistanceModes is{} modes){Main("iteration_threshold_mode",modes.IterationThreshold);Main("interior_mode",modes.Interior);Main("slow_shading",modes.SlowShading);}
  if(header?.GlobalFolds is{} folds){Main("box_folding",folds.Box);Main("box_folding_limit",folds.Limit);Main("box_folding_value",folds.Value);Main("spherical_folding",folds.Sphere);Main("spherical_folding_inner",folds.Inner);Main("spherical_folding_outer",folds.Outer);}
  // delta_DE_method / delta_DE_function: the import resolves "preferred" (0) with nine_fractals.cpp's rule
  // (OfficialNinePolicy.Assess). Write 0 when that rule gives the node's decision, so the official host
  // makes the same choice; otherwise the explicit value.
  bool preferredDelta=slots.Any(s=>s.Source.DeType==1);
  var counts=new int[7];foreach(var s in slots)if(s.Source.OfficialDeFunction is >0 and <=6)counts[s.Source.OfficialDeFunction]+=s.Slot.Repeats;
  int preferredFunction=counts[5]>0?5:Enumerable.Range(1,6).OrderByDescending(i=>counts[i]).ThenBy(i=>i).First();
  int preferredOutput=preferredFunction switch{1=>1,2=>2,3=>4,4=>5,5=>6,6=>7,_=>0};
  bool nodeDelta=header?.Delta==true;
  Main("delta_DE_method",nodeDelta==preferredDelta?0:nodeDelta?1:2);
  int function=node.OfficialOutputFunction==preferredOutput?0:node.OfficialOutputFunction switch{1=>1,2=>2,3=>0,4=>3,5=>4,6=>5,7=>6,_=>0};Main("delta_DE_function",function);
  if(hybrid)Main("repeat_from",(header?.RepeatFrom??0)+1);
  for(int i=1;i<=9;i++){Main("formula_"+i,0);Main("fractal_enable_"+i,false);}
  foreach(var item in slots){int index=hybrid?item.Slot.Slot+1:1;Main("formula_"+index,item.Source.CustomCode is null?item.Source.FormulaId:10000);Main("fractal_enable_"+index,true);
   if(hybrid){Main("formula_iterations_"+index,item.Slot.Repeats);Main("formula_weight_"+index,item.Slot.Weight);Main("formula_start_iteration_"+index,item.Slot.Start);Main("formula_stop_iteration_"+index,item.Slot.Stop);Main("check_for_bailout_"+index,true);}
   int policy=OfficialGpuSources.Metadata(item.Source.FormulaId).ConstantPolicy;if(policy==2&&item.Add){reject("dont_add_c_constant_"+index,"Formula already contains C; an additional authored outer C cannot be represented by the official toggle.");continue;}
   Main("dont_add_c_constant_"+index,policy==1?item.Add:!item.Add);
   foreach(var pair in item.Source.SourceParameters!){string section="fractal_"+index;if(FractSchema.Spec(section,pair.Key) is null){reject(pair.Key,"Named parameter is absent from the pinned official schema.");continue;}if(!FractSchema.IsDefault(new(0,0,0,0,0,section,pair.Key,pair.Value,"")))set(section,pair.Key,pair.Value);}
  }
  return true;
 }
}
