// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
public sealed record TransmissionSamplingControls(bool Enabled=true,int MinimumSamples=4,int MaximumSamples=8,double NoisePercent=1,int TraceDepth=12,int Denoiser=1,bool PreserveGeometry=true,bool PerPixelAdaptive=true,double DispersionGain=0,int SpectralMode=1,double TimeLimitSeconds=0,int Seed=0){
 public int SamplesPerGroup => DispersionGain>0&&SpectralMode==1?2:1;
 public int EffectiveMaximumSamples => SamplesPerGroup==2?Math.Min(256,(MaximumSamples+1)/2*2):MaximumSamples;
 public void Validate(){if(!double.IsFinite(DispersionGain)||DispersionGain<0||DispersionGain>50||MinimumSamples<2||MaximumSamples<MinimumSamples||MaximumSamples>256||!double.IsFinite(NoisePercent)||NoisePercent<0||NoisePercent>100||TraceDepth<2||TraceDepth>32||Denoiser<0||Denoiser>4||SpectralMode<0||SpectralMode>1||!double.IsFinite(TimeLimitSeconds)||TimeLimitSeconds<0||TimeLimitSeconds>3600||Seed<0||Seed>1000000)throw new ArgumentException("Sampling: 2<=Min<=Max<=256, noise0..100%, depth2..32, denoiser0..4, dispersion0..50, spectral mode0..1, seconds0..3600, seed0..1000000.");}
}
public sealed record SamplingStatistics(int Samples,int MaximumSamples,double NoisePercent,int ConvergedPixels,int TotalPixels,bool Denoised,int UnresolvedPathPixels,long DispatchedPixelSamples,long TracedPixelSamples=0,long SkippedPixelSamples=0,bool GpuMaskUsed=false,string? GpuMaskFallback=null,double DispersionGain=0,int SpectralMode=1,int Seed=0,string StopReason="Running",double ElapsedSeconds=0,int RequestedMaximumSamples=0);
