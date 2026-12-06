// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 private RenderFrame RenderProgressive(FieldGraph field,RayCamera camera,int width,int height,PreviewQuality quality,BackgroundControls background,FogControls fog,MaterialControls material,LightingControls lighting,AmbientOcclusionControls ao,EnvironmentControls environment,SurfaceTextureControls textures,AuxiliaryLightingControls lights,RenderEffectsControls effects,ColoringControls coloring,CancellationToken cancellation,int rowsPerDispatch,TransmissionSamplingControls settings,Action<RenderFrame>? progress,int firstRow=0,int rowCount=0,bool rawOutput=false,TiledSamplingState? state=null){
  bool region=rowCount>0;int outputHeight=region?rowCount:height;
  if(state is not null&&(!region||!rawOutput))throw new ArgumentException("Timed sampling requires a raw strip.");settings.Validate();var timer=Stopwatch.StartNew();int groupSize=settings.SamplesPerGroup,target=settings.EffectiveMaximumSamples;string stopReason="MaximumSamples";int count=width*outputHeight,done=0,samples=state?.Samples??0;long dispatched=0,traced=0;bool neighbourSamples=ao.Enabled&&ao.Mode==AmbientOcclusionMode.ScreenSpace;bool gpuMask=settings.PerPixelAdaptive&&!neighbourSamples&&!region;string? fallback=neighbourSamples?"screen-space AO requires neighbour samples":settings.PerPixelAdaptive?null:"pixel mask disabled";var mean=state?.Mean??new float[count*4];var previousGroupMean=state?.PreviousGroupMean??(groupSize==2?new float[count*3]:Array.Empty<float>());var noise=state?.Noise??new float[count];var stable=state?.Stable??new byte[count];var active=state?.Active??Enumerable.Repeat(true,count).ToArray();var rows=Enumerable.Repeat(true,outputHeight).ToArray();var capped=state?.Capped??new bool[count];GlobalIlluminationStatistics? giTotal=null;RenderFrame? first=state?.First;double currentNoise=double.PositiveInfinity;
  double Halton(int n,int b){double value=0,factor=1.0/b;for(;n>0;n/=b){value+=factor*(n%b);factor/=b;}return value;}
  RenderFrame Frame(bool denoised=false){var pixels=(float[])first!.Pixels.Clone();for(int i=0;i<count;i++){int k=i*8,m=i*4;float alpha=mean[m+3];for(int c=0;c<3;c++)pixels[k+c]=alpha>1e-8f?mean[m+c]/alpha:0;pixels[k+3]=alpha;}return first with{Pixels=pixels,GlobalIlluminationStatistics=giTotal,SamplingDiagnostics=quality.CaptureTransmissionDiagnostics?new(noise.Select(v=>(float)(Math.Sqrt(v)*100)).ToArray(),active.Select(v=>!v).ToArray(),(bool[])capped.Clone()):null,SamplingStatistics=new(samples,target,currentNoise,done,count,denoised,capped.Count(x=>x),dispatched,traced,dispatched-traced,gpuMask,fallback,settings.DispersionGain,settings.SpectralMode,settings.Seed,stopReason,timer.Elapsed.TotalSeconds,settings.MaximumSamples)};}
  int end=state is null?target:state.Advance&&!state.Finished?Math.Min(target,samples+groupSize):samples;
  if(samples>0)done=active.Count(value=>!value);
  for(int sample=samples;sample<end;sample++){
   cancellation.ThrowIfCancellationRequested();int group=sample/groupSize,jitter=group+settings.Seed*17;double dx=group==0?0:Halton(jitter,2)-.5,dy=group==0?0:Halton(jitter,3)-.5;
   double ox=(camera.RightExtent-camera.Left)/width*dx,oy=(camera.Top-camera.Bottom)/height*dy;var cam=camera with{Left=camera.Left+ox,RightExtent=camera.RightExtent+ox,Top=camera.Top+oy,Bottom=camera.Bottom+oy};
   for(int y=0;y<outputHeight;y++)rows[y]=region||neighbourSamples||Enumerable.Range(y*width,width).Any(i=>active[i]);
   for(int y=0;y<outputHeight;y+=rowsPerDispatch){int n=Math.Min(rowsPerDispatch,outputHeight-y);if(Enumerable.Range(y,n).Any(r=>rows[r])){long dispatchedBlock=(long)n*width;dispatched+=dispatchedBlock;traced+=gpuMask?Enumerable.Range(y*width,n*width).Count(i=>active[i]):dispatchedBlock;}}
   var image=region?SamplingRegion(width,height,firstRow,outputHeight,(start,n)=>RenderSingle(field,cam,width,height,quality with{SampleIndex=sample,CaptureTransmissionDiagnostics=true},background,fog,material,lighting,ao,environment,textures,lights,effects with{HdrBlur=new(),ChromaticAberration=new()},coloring,cancellation,rowsPerDispatch,firstRow:start,rowCount:n)):RenderSingle(field,cam,width,height,quality with{SampleIndex=sample,CaptureTransmissionDiagnostics=true},background,fog,material,lighting,ao,environment,textures,lights,effects with{HdrBlur=new(),ChromaticAberration=new()},coloring,cancellation,rowsPerDispatch,rows,gpuMask?active:null);
   giTotal=GlobalIlluminationStatistics.Sum(new[]{giTotal,image.GlobalIlluminationStatistics});first??=image;samples=sample+1;bool completeGroup=samples%groupSize==0;float maximumNoise=0;
   for(int i=0;i<count;i++){
    if(!active[i])continue;int k=i*8,m=i*4;float alpha=image.Pixels[k+3],difference=0,brightness=0;
    for(int c=0;c<4;c++){float v=c==3?alpha:image.Pixels[k+c]*alpha;float old=mean[m+c];mean[m+c]+=(v-old)/samples;if(c<3){float change=mean[m+c]-old;difference+=change*change;brightness+=mean[m+c]/3;}}
    if(image.TransmissionDiagnostics is {} map){int q=i*4;capped[i]|=map.Throughput[q]>.05f||map.Throughput[q+1]>.05f||map.Throughput[q+2]>.05f||map.Throughput[q+3]>.05f;}
    if(!completeGroup)continue;
    int noiseSamples=samples/groupSize,minimumNoiseSamples=Math.Max(2,(settings.MinimumSamples+groupSize-1)/groupSize);
    if(groupSize==2){difference=0;for(int c=0;c<3;c++){int g=i*3+c;float change=mean[m+c]-previousGroupMean[g];difference+=change*change;previousGroupMean[g]=mean[m+c];}}
    // Mandelbulber2.34: squared change of running RGB mean, HDR brightness normalization,
    // minimum-sample accumulation, then exponential noise filtering. No filter feeds the estimator.
    difference/=3;if(brightness>1)difference/=brightness*brightness*brightness;
    if(noiseSamples==2)noise[i]=difference;else if(noiseSamples<minimumNoiseSamples)noise[i]+=difference;else if(noiseSamples==minimumNoiseSamples)noise[i]=(noise[i]+difference)/minimumNoiseSamples;else noise[i]+=.1f*(difference-noise[i]);
    
    maximumNoise=Math.Max(maximumNoise,noise[i]);
    if(settings.DispersionGain==0&&samples>=settings.MinimumSamples&&settings.NoisePercent>0&&!capped[i]&&Math.Sqrt(noise[i])<settings.NoisePercent/100){if(++stable[i]>=2){active[i]=false;done++;}}else stable[i]=0;
   }
   if(!completeGroup)continue;
   currentNoise=Math.Sqrt(maximumNoise)*100;
   if(done==count)stopReason="NoiseTarget";
   else if(samples<target&&state is null&&settings.TimeLimitSeconds>0&&timer.Elapsed.TotalSeconds>=settings.TimeLimitSeconds)stopReason="TimeLimit";
   else if(samples<target)stopReason="Running";else stopReason="MaximumSamples";
   if(progress is not null)progress(FinalizeSampling(Frame(),effects,cancellation:cancellation));
   cancellation.ThrowIfCancellationRequested();
   if(stopReason=="NoiseTarget"||stopReason=="TimeLimit")break;
  }
  cancellation.ThrowIfCancellationRequested();
  if(state is not null){
   state.Samples=samples;state.Finished|=stopReason=="NoiseTarget"||samples==target;state.First=first;
   state.Mean=mean;state.PreviousGroupMean=previousGroupMean;state.Noise=noise;state.Stable=stable;state.Active=active;state.Capped=capped;
   if(state.Advance)return first!;
  }
  var result=Frame();if(rawOutput)return result with{SamplingFilm=new(noise,Array.Empty<float>(),capped,null,null)};
  if(settings.Denoiser>0&&samples>=settings.MinimumSamples){result=TransmissionDenoiser.Apply(result,noise,capped,settings.Denoiser,settings.PreserveGeometry,samples,cancellation);result=result with{SamplingStatistics=result.SamplingStatistics! with{Denoised=true}};}
  return FinalizeSampling(result,effects,cancellation:cancellation);
 }
 private RenderFrame FinalizeSampling(RenderFrame frame,RenderEffectsControls effects,int fullFrameHeight=0,int firstRow=0,bool adjustImage=true,CancellationToken cancellation=default){
  // Accumulate and denoise linear radiance; display adjustment/clipping belongs after the mean.
  var image=effects.EffectiveImage;var pixels=(float[])frame.Pixels.Clone();if(adjustImage)for(int i=0;i<frame.Width*frame.Height;i++){int k=i*8;double r=Math.Max((pixels[k]*image.Brightness-.5)*image.Contrast+.5,0),g=Math.Max((pixels[k+1]*image.Brightness-.5)*image.Contrast+.5,0),b=Math.Max((pixels[k+2]*image.Brightness-.5)*image.Contrast+.5,0);if(image.Hdr){r=Math.Tanh(r);g=Math.Tanh(g);b=Math.Tanh(b);}double v=Math.Sqrt(r*r*.299+g*g*.587+b*b*.114);pixels[k]=(float)Math.Pow(Math.Clamp(v+(r-v)*image.Saturation,0,1),1/image.Gamma);pixels[k+1]=(float)Math.Pow(Math.Clamp(v+(g-v)*image.Saturation,0,1),1/image.Gamma);pixels[k+2]=(float)Math.Pow(Math.Clamp(v+(b-v)*image.Saturation,0,1),1/image.Gamma);}
  if(effects.EffectiveHdrBlur.Enabled||effects.EffectiveChromaticAberration.Enabled){var buffer=new float[frame.Width*frame.Height*11];for(int i=0;i<frame.Width*frame.Height;i++)Array.Copy(pixels,i*8,buffer,i*11,8);var hdr=effects.EffectiveHdrBlur;if(hdr.Enabled)buffer=ExecutePost(fullFrameHeight>0?"mh_window_hdr_blur":"mh_hdr_blur",buffer,new float[]{frame.Width,frame.Height,(float)hdr.Radius,(float)hdr.Intensity,firstRow,fullFrameHeight>0?fullFrameHeight:frame.Height},frame.Width*frame.Height,cancellation);var chromatic=effects.EffectiveChromaticAberration;if(chromatic.Enabled)buffer=ExecutePost(fullFrameHeight>0?"mh_window_chromatic":"mh_chromatic",buffer,new float[]{frame.Width,frame.Height,(float)chromatic.Radius,(float)chromatic.Intensity,chromatic.Reverse?1:0,firstRow,fullFrameHeight>0?fullFrameHeight:frame.Height},frame.Width*frame.Height,cancellation);for(int i=0;i<frame.Width*frame.Height;i++)Array.Copy(buffer,i*11,pixels,i*8,8);}
  return frame with{Pixels=pixels};
 }

}




