// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Orbit;
namespace Mandelhopper.Core;
/// <summary>calculate_distance.cpp Boolean OR/AND, composed from existing Fields.
/// Official detail-dependent SUB and per-object materials are not approximated.</summary>
internal static class FractBooleanAdapter{
 internal static FieldGraph? Read(FractAccess a,FractSlot[] slots){
  if(a.B("hybrid_fractal_enable")){a.Unsupported("boolean_operators","Simultaneous Hybrid/Boolean scene is not validated.");return null;}
  int globalIterations=a.I("N"),method=a.I("delta_DE_method"),function=a.I("delta_DE_function");
  if(method is <0 or >2||function is <0 or >6)throw new NotSupportedException("Unknown Boolean DE policy.");
  if(!slots[0].Enabled||slots[0].FormulaId==0){a.Unsupported("formula_1","Boolean base slot must be enabled; no substitute base is selected.");return null;}
  FieldGraph? result=null;int material=slots[0].MaterialId;
  foreach(var slot in slots){
   if(!slot.Enabled||slot.FormulaId==0)continue;
   if(FractOrbitBindings.IsTransform(slot.FormulaId)){a.Unsupported("formula_"+slot.Index,"A Boolean operand needs a complete distance field, not a without-DE Transform.");return null;}
   int iterations=a.I("formula_maxiter_"+slot.Index);if(a.B("iteration_fog_enable")&&iterations!=globalIterations){a.Unsupported("iteration_fog_enable","Boolean iteration fog requires matching global/local iteration budgets until separate fog normalization metadata is bound.");return null;}
   var source=FractFormulaAdapter.ReadSource(a,slot,iterations,true);if(source is null)return null;
   var node=(OrbitProgramFieldNode)source.Root;if(method==2&&function==0&&node.Program.Steps.OfType<OfficialKernelStep>().Any(t=>t.DeType==1&&t.AnalyticFunction==0)){a.Unsupported("delta_DE_method","A Boolean Delta operand has no analytic output function. Keep preferred/Delta or explicitly select the final DE function; no silent analytic substitution.");return null;}DistanceProfile? distance=function switch{0=>node.Distance,1=>DistanceProfile.Linear,2=>DistanceProfile.Logarithmic,3=>DistanceProfile.PseudoKleinian,4=>DistanceProfile.JosKleinian,_=>DistanceProfile.Custom};
   var field=NineHybridScene.Build(new[]{NineHybridScene.FromField(source)},node.Iteration.MaximumIterations,delta:method==1,distance:distance,bailout:slot.Bailout,officialForceAnalytic:method==2,officialOutputFunction:function);
   if(slot.MaterialId!=material)field=FieldOrbitMaterial.Apply(field,slot.MaterialId);
   // Global placement is inside each local Boolean placement in the official call order.
   field=FractPlacementAdapter.Read(a,field);
   string suffix="_"+slot.Index;var position=a.V("formula_position"+suffix);var rotation=a.V("formula_rotation"+suffix);var repeat=a.V("formula_repeat"+suffix);double scale=a.D("formula_scale"+suffix);
   if(scale<=0)throw new ArgumentException("Boolean formula scale must be positive; no signed-distance substitution.");
   var coordinateRotation=FractPlacementAdapter.Rotation(rotation);var localToWorld=coordinateRotation.Inverse() with{M03=position.X,M13=position.Y,M23=position.Z};
   if(FieldSeedRepeat.Active(repeat)){field=FieldTransformNode.Apply(field,new FieldAffine(M00:scale,M11:scale,M22:scale));field=FieldRepeatNode.Apply(field,repeat);field=FieldTransformNode.Apply(field,localToWorld);}else{localToWorld=localToWorld.Compose(new FieldAffine(M00:scale,M11:scale,M22:scale));field=FieldTransformNode.Apply(field,localToWorld);}
   if(result is null){result=field;continue;}
   int op=a.I("boolean_operator_"+(slot.Index-1));if(op is <0 or >2)throw new NotSupportedException("Unknown official Boolean operator.");
   bool smooth=a.B("smooth_de_combine_enable"+suffix);double smoothDistance=a.D("smooth_de_combine_distance"+suffix);
   result=FieldGraphComposer.OfficialBoolean(result,field,op==1?CsgOperation.Union:op==0?CsgOperation.Intersection:CsgOperation.Subtraction,smooth,smoothDistance);
  }
  a.Issues.Add(new("mapping","boolean","Official hard OR/AND uses existing Boolean Fields and complete-field transforms; local Julia/W/iteration counts preserved. Per-object material IDs select the shared material table; Ordered local/global repeats preserve their coordinate frames; SUB follows the official detail/normal-mode distance law.",false));
  return result;
 }
}
