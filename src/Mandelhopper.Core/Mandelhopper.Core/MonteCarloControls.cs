// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>Primary-ray Monte Carlo settings, independent of optical branch sampling.</summary>
public sealed record MonteCarloControls(bool Enabled=false,int MinimumSamples=10,int MaximumSamples=100,double NoisePercent=1,bool Adaptive=true,int Seed=0,double TimeLimitSeconds=0){
 public CameraDispersionControls? CameraDispersion {get;init;}
 public CameraDispersionControls EffectiveCameraDispersion=>CameraDispersion??new();
 public MonteCarloDenoiseControls? Denoising {get;init;}
 public bool SoftShadows {get;init;}
 public OfficialMonteCarloGiControls? GlobalIllumination {get;init;}
 public MonteCarloDenoiseControls EffectiveDenoising=>Denoising??new();
 // Stride1 retains the official shared RNG. Cached Fog GI uses a separate stream.
 public static bool RequiresFullVolumeLighting(CameraEffectsControls? effects,FogControls? fog)=>false;
 public static bool UsesIndependentFogGiSampling(CameraEffectsControls? effects,FogControls? fog)=>effects?.MonteCarlo is{Enabled:true,GlobalIllumination:{Enabled:true,Volumetric:false,FogIllumination:true}}&&fog?.LightingSampleStride>1;
 public static void EnsureVolumeCompatibility(CameraEffectsControls? effects,FogControls? fog)=>EnsureVolumeCompatibility(effects,fog,false);
 public static void EnsureVolumeCompatibility(CameraEffectsControls? effects,FogControls? fog,bool interactive){fog?.Validate();}
 public void Validate(){EffectiveCameraDispersion.Validate();GlobalIllumination?.Validate();EffectiveDenoising.Validate();if(MinimumSamples<1||MaximumSamples<MinimumSamples||MaximumSamples>65536||!double.IsFinite(NoisePercent)||NoisePercent<0||NoisePercent>100||Seed<0||Seed>1000000||!double.IsFinite(TimeLimitSeconds)||TimeLimitSeconds<0||TimeLimitSeconds>86400)throw new ArgumentException("Monte Carlo:1<=Min<=Max<=65536,noise0..100%,seed0..1000000,time0..86400seconds.");}
 public static void EnsureCompatibility(CameraEffectsControls? effects,MaterialControls? material=null,LightingControls? lighting=null)=>EnsureCompatibility(effects,material,lighting,0);
 public static void EnsureCompatibility(CameraEffectsControls? effects,MaterialControls? material,LightingControls? lighting,int previewBudget){if(effects?.MonteCarlo is not{Enabled:true} mc)return;mc.Validate();UnifiedSamplingPlan.Create(mc,material??new(),previewBudget);if(mc.EffectiveCameraDispersion.Enabled&&MaterialControls.NeedsOptics(material)&&(mc.EffectiveCameraDispersion.DispersionGain>=100||material?.Transmission?.Quality!=2))throw new NotSupportedException("Primary camera dispersion with optics requires Q2 and gain below100 for positive wavelength-dependent IOR factors.");if(lighting?.GlobalIllumination is{Enabled:true,OfficialMonteCarlo:false})throw new NotSupportedException("Primary Monte Carlo with the legacy non-official GI estimator needs separate validation. Deterministic Q2 optical branches remain supported.");if(mc.GlobalIllumination is{Enabled:true}&&MaterialControls.NeedsOptics(material)&&(material?.Transmission is{Transparency:>0,Quality:not 2}||material?.SceneMaterials?.Entries.Any(e=>e.Material.Transmission is{Transparency:>0,Quality:not 2})==true))throw new NotSupportedException("Official MC GI with transmission requires Q2 official optical interfaces.");if(effects.EffectiveDepthOfField is{Enabled:true} dof&&(!((float)dof.Focus>0)||!float.IsFinite((float)dof.Focus)))throw new ArgumentException("Monte Carlo aperture DOF requires positive finite focus distance.");}
}
/// <summary>A single primary-ray sample; the public rendering loop owns accumulation.</summary>
public sealed record PrimaryRaySample(int Index=0,int Seed=0,bool DepthOfField=false,double Radius=10,double Focus=6){
 public CameraDispersionControls? CameraDispersion {get;init;}
 public CameraDispersionControls EffectiveCameraDispersion=>CameraDispersion??new();
 public bool SoftShadows {get;init;}
 public bool FogIllumination {get;init;}
 public void Validate(){EffectiveCameraDispersion.Validate();if(Index<0||Index>65535||Seed<0||Seed>1000000||!double.IsFinite(Radius)||Radius<0||Radius>200||!double.IsFinite(Focus)||Focus<0||Focus>10000||DepthOfField&&(float)Focus<=0)throw new ArgumentException("Invalid primary Monte Carlo ray sample.");}
}

public sealed record OfficialMonteCarloGiControls(bool Enabled=false,int Bounces=5,double RadianceLimit=10,bool UseReflectance=false){public bool Volumetric {get;init;} public bool FogIllumination {get;init;} public void Validate(){if(Bounces<0||Bounces>16||!double.IsFinite(RadianceLimit)||RadianceLimit<.001||RadianceLimit>1e10)throw new ArgumentException("Official MC GI requires depth0..16 and radiance limit.001..1e10.");}}






