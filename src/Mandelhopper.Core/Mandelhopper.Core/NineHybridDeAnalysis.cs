// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Orbit;
namespace Mandelhopper.Core;

public sealed record NineHybridDeDecision(DistanceProfile Profile, bool Delta, bool AnalyticCertified, string Reason);

// This is deliberately a proof whitelist, not an inference from formula names.
// Any new Step must be reviewed against its orbit and derivative implementation.
public static class NineHybridDeAnalysis
{
 public static NineHybridDeDecision Assess(IReadOnlyList<HybridOrbitSlot> slots,int iterations,bool forceDelta,DistanceProfile? requestedProfile=null)
 {
  var active=slots.Where(s=>s.Enabled&&s.Program.Steps.Count>0).ToArray();
  if(active.Length==0)throw new ArgumentException("No enabled nine-slot formula remains.");
  var kinds=active.Select(s=>s.Distance).Distinct().ToArray();
  var special=kinds.Where(k=>k is DistanceProfile.JosKleinian or DistanceProfile.PseudoKleinian or DistanceProfile.Custom).ToArray();
  if(special.Length>0){
   if(kinds.Length!=1||requestedProfile is {} rp&&rp!=kinds[0])throw new ArgumentException("Nine-slot special DE cannot be mixed with another distance profile; no validated common estimator exists.");
   return new(kinds[0],false,false,active.Length==1?"Dedicated source DE retained; generic radial Delta does not apply.":"Dedicated DE retained, but cross-slot surface accuracy is not certified; inspect the result.");
  }
  var profile=requestedProfile??(kinds.Length==1?kinds[0]:DistanceProfile.Linear);
  if(profile is not (DistanceProfile.Linear or DistanceProfile.Logarithmic or DistanceProfile.Ifs))
   throw new ArgumentException("Requested nine-slot DE needs an explicit validated adapter.");
  string? reason=null;
  if(kinds.Length!=1||kinds[0]!=profile)reason="Source DE profiles differ from the shared output profile.";
  else if(active.Any(s=>s.Weight!=1))reason="Fractional slot weight blends orbit length and DE; an analytic bound has not been proved.";
  else if(active.Any(s=>s.Start!=0||s.Stop<iterations-1))reason="Slot windows can leave an unproved schedule or orbit gap.";
  else if(active.Length>1&&active.Any(s=>s.Program.Steps.Any(t=>!KnownDerivative(t))))reason="At least one Step has no certified shared-orbit derivative rule: "+active.SelectMany(s=>s.Program.Steps).First(t=>!KnownDerivative(t)).GetType().Name+".";
  else if(active.Length>1&&profile==DistanceProfile.Logarithmic)reason="Cross-slot logarithmic DE composition has not been proved.";
  if(reason is null&&forceDelta)reason="Delta DE explicitly requested.";
  return new(profile,reason is not null,reason is null,reason??"All active Steps and full-weight transforms have compatible analytic derivative updates.");
 }
 private static bool KnownDerivative(OrbitStep step)=>step switch
 {
  TranslateStep or CPixelStep or AbsoluteStep or BoxFoldStep or TgladFoldStep or SortPairStep or EulerRotationStep or IfsRotationStep or MatrixEulerRotationStep =>true,
  ScaleStep s=>s.Derivative is DerivativePolicy.MultiplyAbsolute or DerivativePolicy.MultiplyAbsolutePlusOne,
  SphericalFoldStep s=>s.MinRadiusSquared>0&&s.FixedRadiusSquared>=s.MinRadiusSquared,
  DerivativeAffineStep=>true,
  _=>false
 };
}
