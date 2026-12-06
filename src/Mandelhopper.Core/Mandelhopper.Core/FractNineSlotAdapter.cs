// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Mandelhopper.Orbit;
namespace Mandelhopper.Core;
/// <summary>Import uses the same editable orbit composition as GH. Unknown slot parameters still block the complete scene.</summary>
internal static class FractNineSlotAdapter
{
 public static FieldGraph? Read(FractAccess a,FractSlot[] slots)
 {
  if(a.B("boolean_operators")){a.Unsupported("boolean_operators","Boolean/Hybrid combination requires the separate Boolean graph adapter.");return null;}
  int iterations=a.I("N"),repeat=a.I("repeat_from"),method=a.I("delta_DE_method"),function=a.I("delta_DE_function");
  if(method is <0 or >2||function is <0 or >6){a.Unsupported("delta_DE_method","This validated basic-formula bridge supports preferred/forced analytic/Delta and preferred/linear/log DE. Specialized DE imports need their own parameter adapter.");return null;}
  var sources=new HybridOrbitSlot[9];bool failed=false;
  for(int i=0;i<9;i++)
  {
   var slot=slots[i];
   if(!slot.Enabled||slot.FormulaId==0){sources[i]=NineHybridScene.FromProgram(new OrbitProgram()) with{Enabled=false,Iteration=new(){AddConstant=false,MaximumIterations=iterations,InitialW=slot.InitialW}};continue;}
   try
   {
    bool checkForBailout=a.B("check_for_bailout_"+slot.Index);
    var field=FractFormulaAdapter.ReadSource(a,slot,iterations);if(field is null){failed=true;continue;}
    sources[i]=NineHybridScene.FromField(field) with{Name=slot.FormulaName,Repeats=slot.Repeats,Weight=slot.Weight,Start=slot.Start,Stop=slot.Stop,CheckForBailout=checkForBailout};
   }
   catch(Exception e)when(e is ArgumentException or InvalidOperationException or NotSupportedException)
   {a.Unsupported("formula_"+slot.Index,e.Message);failed=true;}
  }
  if(failed)return null;
  var enabled=slots.Where(s=>s.Enabled&&s.FormulaId!=0).ToArray();if(enabled.Length==0){a.Unsupported("hybrid_fractal_enable","No enabled formulas; no default substituted.");return null;}
  // Source Julia/constant policy is global for Hybrid, local only for Boolean mode (nine_fractals.cpp).
  var fractalSources=enabled.Where(s=>!FractOrbitBindings.IsTransform(s.FormulaId)).ToArray();
  if(fractalSources.Length==0)a.Issues.Add(new("mapping","hybrid-de-policy","Official nine_fractals.cpp permits transform-only Hybrid: preferred DE counts tie at zero and choose Linear. Transform derivative updates and explicit DE overrides remain authoritative; no extra fractal stage is inserted.",false));
  DistanceProfile? requested=function switch{1=>DistanceProfile.Linear,2=>DistanceProfile.Logarithmic,3=>DistanceProfile.PseudoKleinian,4=>DistanceProfile.JosKleinian,5 or 6=>DistanceProfile.Custom,_=>null};
  var fieldResult=NineHybridScene.Build(sources,iterations,repeat-1,method==1,requested,officialForceAnalytic:method==2,officialOutputFunction:function);
  a.Issues.Add(new("mapping","nine-slot","Existing nine-slot engine: shared official formula core, inclusive schedule/weights, shared orbit. All unconsumed source parameters remain blockers. Global formula_material_id selects the shared Hybrid material; local material IDs are Boolean settings. No rendering started.",false));
  // Keep the official Hybrid switch (no native effect) so the Writer exports a one-slot Hybrid as Hybrid.
  if(fieldResult.Root is OrbitProgramFieldNode node&&node.Program.Steps.Count>0&&node.Program.Steps[0] is NineHybridHeaderStep header){var steps=node.Program.Steps.ToList();steps[0]=header with{OfficialHybrid=true};fieldResult=fieldResult with{Root=node with{Program=new OrbitProgram(steps)}};}
  return fieldResult;
 }
}
