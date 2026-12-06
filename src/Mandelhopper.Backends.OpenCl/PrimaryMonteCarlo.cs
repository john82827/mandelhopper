// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Diagnostics;using System.Threading;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 private RenderFrame RenderPrimaryMonteCarlo(FieldGraph field,RayCamera camera,int width,int height,PreviewQuality quality,BackgroundControls background,FogControls fog,MaterialControls material,LightingControls lighting,AmbientOcclusionControls ao,EnvironmentControls environment,SurfaceTextureControls textures,AuxiliaryLightingControls lights,RenderEffectsControls effects,ColoringControls coloring,CameraEffectsControls cameraEffects,CancellationToken token,int dispatchRows,Action<RenderFrame>? progress,int firstRow=0,int rowCount=0,bool rawOutput=false,TiledSamplingState? state=null){
  bool region=rowCount>0;int outputHeight=region?rowCount:height;
  if(state is not null&&(!region||!rawOutput))throw new ArgumentException("Timed sampling requires a raw strip.");
  if(width<1||height<1||(long)width*outputHeight>(region?4194304:16777216)||dispatchRows<1)throw new ArgumentException("Primary MC requires positive dimensions/dispatch rows and at most16777216pixels, matching regular Capture.");token.ThrowIfCancellationRequested();
  var plan=UnifiedSamplingPlan.Create(cameraEffects.MonteCarlo!,material,quality.PreviewSamplingBudget);var settings=plan.Primary;var optical=plan.Optical;int groupSize=plan.GroupSize;var dof=cameraEffects.EffectiveDepthOfField;var denoising=settings.EffectiveDenoising;bool filterGeometry=denoising.Enabled&&denoising.PreserveGeometry;int count=checked(width*outputHeight),samples=state?.Samples??0,converged=0;long dispatched=0;var giSamples=new System.Collections.Generic.List<GlobalIlluminationStatistics?>();var mean=state?.Mean??new float[count*4];var previousGroupMean=state?.PreviousGroupMean??(groupSize==2?new float[count*3]:Array.Empty<float>());var noise=state?.Noise??new float[count];var filterNoise=state?.FilterNoise??(denoising.Enabled?new float[count]:Array.Empty<float>());var inverseDepth=state?.InverseDepth??(filterGeometry?new float[count]:Array.Empty<float>());var normalMean=state?.NormalMean??(filterGeometry?new float[count*3]:Array.Empty<float>());var stable=state?.Stable??new byte[count];var active=state?.Active??Enumerable.Repeat(true,count).ToArray();var rows=Enumerable.Repeat(true,outputHeight).ToArray();var capped=state?.Capped??new bool[count];RenderFrame? first=state?.First,lastDisplay=null;var timer=Stopwatch.StartNew();string reason="Running";double maximumNoise=0;
  RenderFrame Film(){var pixels=(float[])first!.Pixels.Clone();for(int i=0;i<count;i++){int k=i*8,m=i*4;float alpha=mean[m+3];for(int c=0;c<3;c++)pixels[k+c]=alpha>1e-8?mean[m+c]/alpha:0;pixels[k+3]=alpha;}return first with{Pixels=pixels,ProgressStage=$"Monte Carlo {samples}/{settings.MaximumSamples}; geometry channels from first sample",GlobalIlluminationStatistics=GlobalIlluminationStatistics.Sum(giSamples),SamplingStatistics=new(samples,settings.MaximumSamples,maximumNoise,converged,count,false,capped.Count(v=>v),dispatched,dispatched,0,false,"whole-row dispatch; pixel convergence freezes film only",optical?.DispersionGain??0,optical?.SpectralMode??0,settings.Seed,reason,timer.Elapsed.TotalSeconds,settings.MaximumSamples)};}
  RenderFrame Display(){var frame=Film();if(denoising.Enabled&&samples>=3){float[]? depths=filterGeometry?inverseDepth.Select(v=>v>0?1/v:1e20f).ToArray():null;frame=DenoiseMonteCarloFrame(frame,filterNoise,capped,denoising.Strength,denoising.PreserveGeometry,samples,token,depths,filterGeometry?normalMean:null);frame=frame with{SamplingStatistics=frame.SamplingStatistics! with{Denoised=true}};}if(optical is{Denoiser:>0}&&samples>=optical.MinimumSamples){frame=TransmissionDenoiser.Apply(frame,noise,capped,optical.Denoiser,optical.PreserveGeometry,samples,token);frame=frame with{SamplingStatistics=frame.SamplingStatistics! with{Denoised=true}};}frame=FinalizeSampling(frame,effects,cancellation:token);return frame with{SamplingStatistics=frame.SamplingStatistics! with{ElapsedSeconds=timer.Elapsed.TotalSeconds}};}
  bool neighbourSamples=ao.Enabled&&ao.Mode==AmbientOcclusionMode.ScreenSpace;
  int end=state is null?settings.MaximumSamples:state.Advance&&!state.Finished?Math.Min(settings.MaximumSamples,samples+groupSize):samples;
  if(samples>0)converged=active.Count(value=>!value);
  for(int sample=samples;sample<end;sample++){
   if(sample>0&&sample%groupSize==0&&state is null&&settings.TimeLimitSeconds>0&&timer.Elapsed.TotalSeconds>=settings.TimeLimitSeconds){reason="TimeLimit";break;}
   token.ThrowIfCancellationRequested();
   for(int y=0;y<outputHeight;y++)rows[y]=region||neighbourSamples||Enumerable.Range(y*width,width).Any(i=>active[i]);
   for(int y=0;y<outputHeight;y+=dispatchRows){int n=Math.Min(dispatchRows,outputHeight-y);if(Enumerable.Range(y,n).Any(r=>rows[r]))dispatched+=(long)n*width;}
   var ray=new PrimaryRaySample(sample/groupSize,settings.Seed,dof.Enabled,dof.Radius,dof.Focus){SoftShadows=settings.SoftShadows,FogIllumination=settings.GlobalIllumination is{Enabled:true,Volumetric:false,FogIllumination:true},CameraDispersion=settings.CameraDispersion};
   var frame=region?SamplingRegion(width,height,firstRow,outputHeight,(start,n)=>RenderSingle(field,camera,width,height,quality with{MonteCarloRay=ray,SampleIndex=sample,CaptureTransmissionDiagnostics=true},background,fog,material,lighting,ao,environment,textures,lights,effects with{HdrBlur=new(),ChromaticAberration=new()},coloring,token,dispatchRows,firstRow:start,rowCount:n)):RenderSingle(field,camera,width,height,quality with{MonteCarloRay=ray,SampleIndex=sample,CaptureTransmissionDiagnostics=true},background,fog,material,lighting,ao,environment,textures,lights,effects with{HdrBlur=new(),ChromaticAberration=new()},coloring,token,dispatchRows,rows);first??=frame;giSamples.Add(frame.GlobalIlluminationStatistics);samples=sample+1;bool completeGroup=samples%groupSize==0;float max=0;
   if(denoising.Enabled)Array.Clear(filterNoise);for(int i=0;i<count;i++){if(!active[i])continue;int k=i*8,m=i*4;float alpha=frame.Pixels[k+3],difference=0,brightness=0;for(int c=0;c<4;c++){float value=c==3?alpha:frame.Pixels[k+c]*alpha,old=mean[m+c];mean[m+c]+=(value-old)/samples;if(c<3){float delta=mean[m+c]-old;difference+=delta*delta;brightness+=mean[m+c]/3;}}
    if(filterGeometry){float z=frame.Pixels[k+4],iz=z>0?1/z:1e-20f;inverseDepth[i]+=(iz-inverseDepth[i])/samples;if(frame.SurfaceNormals is null)throw new InvalidOperationException("Primary MC geometry filter requires exported world normals.");for(int c=0;c<3;c++){int at=i*3+c;normalMean[at]+=(frame.SurfaceNormals[at]-normalMean[at])/samples;}}
    if(frame.TransmissionDiagnostics is{} map){int q=i*4;capped[i]|=map.Throughput[q]>.05||map.Throughput[q+1]>.05||map.Throughput[q+2]>.05||map.Throughput[q+3]>.05;}
    if(!completeGroup)continue;if(groupSize==2){difference=0;for(int c=0;c<3;c++){int at=i*3+c;float delta=mean[m+c]-previousGroupMean[at];difference+=delta*delta;previousGroupMean[at]=mean[m+c];}}
    difference/=3;if(brightness>1)difference/=brightness*brightness*brightness;if(denoising.Enabled)filterNoise[i]=difference;int groups=samples/groupSize,minimum=Math.Max(2,(settings.MinimumSamples+groupSize-1)/groupSize);if(groups==2)noise[i]=difference;else if(groups<minimum)noise[i]+=difference;else if(groups==minimum)noise[i]=(noise[i]+difference)/minimum;else noise[i]+=.1f*(difference-noise[i]);max=Math.Max(max,noise[i]);
    if(settings.Adaptive&&optical?.DispersionGain is not >0&&groups>=minimum&&settings.NoisePercent>0&&!capped[i]&&Math.Sqrt(noise[i])<settings.NoisePercent/100){if(++stable[i]>=2){active[i]=false;converged++;}}else stable[i]=0;
   }
   if(!completeGroup)continue;maximumNoise=samples<2?0:Math.Sqrt(max)*100;reason=converged==count?"NoiseTarget":sample+1==settings.MaximumSamples?"MaximumSamples":state is null&&settings.TimeLimitSeconds>0&&timer.Elapsed.TotalSeconds>=settings.TimeLimitSeconds?"TimeLimit":"Running";
   token.ThrowIfCancellationRequested();if(progress is not null){lastDisplay=Display();progress(lastDisplay);}if(reason!="Running")break;
  }
  token.ThrowIfCancellationRequested();
  if(state is not null){
   state.Samples=samples;state.Finished|=reason=="NoiseTarget"||samples==settings.MaximumSamples;state.First=first;
   state.Mean=mean;state.PreviousGroupMean=previousGroupMean;state.Noise=noise;state.FilterNoise=filterNoise;
   state.InverseDepth=inverseDepth;state.NormalMean=normalMean;state.Stable=stable;state.Active=active;state.Capped=capped;
   if(state.Advance)return first!;
  }
  if(rawOutput)return Film() with{SamplingFilm=new(noise,filterNoise,capped,filterGeometry?inverseDepth:null,filterGeometry?normalMean:null)};var result=lastDisplay??Display();return result with{SamplingStatistics=result.SamplingStatistics! with{StopReason=reason,ElapsedSeconds=timer.Elapsed.TotalSeconds}};
 }
}





