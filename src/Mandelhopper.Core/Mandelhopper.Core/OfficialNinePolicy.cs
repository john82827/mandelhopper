// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Orbit;
namespace Mandelhopper.Core;
// Official nine_fractals.cpp policy, independent of formula IDs/names. Formula
// metadata is produced by the shared native registry, not a whitelist of recipes.
internal static class OfficialNinePolicy
{
 internal static bool Applies(IReadOnlyList<HybridOrbitSlot> slots)=>slots.Where(s=>s.Enabled&&s.Program.Steps.Count>0).All(s=>s.Program.Steps.Any(t=>t is OfficialKernelStep)&&s.Program.Steps.All(t=>t is OfficialKernelStep or CPixelStep));
 internal static (NineHybridDeDecision Decision,int Output) Assess(IReadOnlyList<HybridOrbitSlot> slots,int iterations,bool delta,DistanceProfile? requested,bool forceAnalytic,int explicitFunction){
  var kernels=slots.Where(s=>s.Enabled).SelectMany(s=>s.Program.Steps).OfType<OfficialKernelStep>().ToArray();var first=kernels.FirstOrDefault(s=>s.OfficialDeFunction is >0 and <99)??kernels.FirstOrDefault()??throw new ArgumentException("Official Hybrid requires at least one source-backed formula or transform.");
  bool useDelta=delta||!forceAnalytic&&slots.Where(s=>s.Enabled).SelectMany(s=>s.Program.Steps).OfType<OfficialKernelStep>().Any(s=>s.DeType==1);
  int function=first.OfficialDeFunction;
  if(requested is null&&explicitFunction==0){
   // nine_fractals.cpp selects the shared Hybrid function for both analytic
   // and Delta modes. Its counts are slot repeat settings, not the truncated
   // orbit sequence. A Custom-DE stage must retain aux.dist even when all
   // formula derivatives are analytic (e.g. a DE transform after an IFS).
   var counts=new int[7];
   foreach(var slot in slots.Where(s=>s.Enabled))foreach(var step in slot.Program.Steps.OfType<OfficialKernelStep>())if(step.OfficialDeFunction is >0 and <=6)counts[step.OfficialDeFunction]+=slot.Repeats;
   function=counts[5]>0?5:Enumerable.Range(1,6).OrderByDescending(i=>counts[i]).ThenBy(i=>i).First();
  }
  if(explicitFunction!=0)function=explicitFunction;
  var profile=requested??(function switch{1=>DistanceProfile.Linear,2=>DistanceProfile.Logarithmic,3=>DistanceProfile.PseudoKleinian,4=>DistanceProfile.JosKleinian,5 or 6=>DistanceProfile.Custom,_=>throw new ArgumentException("Unsupported official shared DE function.")});
  int output=profile switch{DistanceProfile.Linear=>1,DistanceProfile.Logarithmic=>2,DistanceProfile.Ifs=>3,DistanceProfile.PseudoKleinian=>4,DistanceProfile.JosKleinian=>5,DistanceProfile.Custom=>function==6?7:6,_=>0};
  return(new(profile,useDelta,false,"Official Hybrid metadata: source Delta requirement; shared function uses Custom-DE priority, otherwise slot repeat counts (all-zero counts select Linear, as official), in both analytic and Delta modes. Explicit controls override the preferred function."),output);
 }
}
