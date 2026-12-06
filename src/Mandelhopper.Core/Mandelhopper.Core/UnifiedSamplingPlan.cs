// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>One film and one ray evaluation per sample, even with both samplers enabled.</summary>
public sealed record UnifiedSamplingPlan(MonteCarloControls Primary,TransmissionSamplingControls? Optical,int GroupSize){
 public static UnifiedSamplingPlan Create(MonteCarloControls primary,MaterialControls material,int previewBudget=0){
  primary.Validate();if(previewBudget<0||previewBudget>65536)throw new ArgumentException("Preview sampling budget requires0(source)..65536.");var optical=material.Transmission is{Quality:2} t&&MaterialControls.NeedsOptics(material)&&t.EffectiveSampling.Enabled?t.EffectiveSampling:null;
  if(optical is null)return new(previewBudget>0?primary with{MaximumSamples=Math.Min(primary.MaximumSamples,previewBudget),MinimumSamples=Math.Min(primary.MinimumSamples,previewBudget)}:primary,null,1);optical.Validate();
  int group=optical.SamplesPerGroup,maximum=Math.Min(primary.MaximumSamples,optical.EffectiveMaximumSamples),minimum=Math.Max(primary.MinimumSamples,optical.MinimumSamples);
  maximum=maximum/group*group;minimum=(minimum+group-1)/group*group;
  if(previewBudget>0){maximum=Math.Max(group,Math.Min(maximum,previewBudget/group*group));minimum=Math.Min(minimum,maximum);}
  if(maximum<minimum)throw new ArgumentException("Primary MC and Glass Sampling need overlapping sample budgets, including complete spectral pairs.");
  static double Limit(double a,double b)=>a<=0?b:b<=0?a:Math.Min(a,b);
  // Both budgets are ceilings; both minimums and noise targets must be met.
  // A zero noise target disables early convergence in either setting.
  double noise=primary.NoisePercent<=0||optical.NoisePercent<=0?0:Math.Min(primary.NoisePercent,optical.NoisePercent);
  var combined=primary with{MinimumSamples=minimum,MaximumSamples=maximum,NoisePercent=noise,Adaptive=primary.Adaptive&&optical.PerPixelAdaptive,TimeLimitSeconds=Limit(primary.TimeLimitSeconds,optical.TimeLimitSeconds)};
  return new(combined,optical,group);
 }
}
