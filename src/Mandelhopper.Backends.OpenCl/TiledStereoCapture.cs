// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Text.Json;using System.Threading;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public static partial class TiledCaptureRenderer{
 static TiledCaptureResult RunStereo(FieldGraph field,RayCamera basis,CapturePreset preset,int width,int height,int requested,int gpu,double distance,string parent,string name,string units,Func<RenderFrame,RenderFrame>? display,string displayIdentity,CancellationToken token,Action<int>? progress){
  var camera=TiledCapture.FitCamera(basis,width,height);var effects=preset.CameraEffects!;var plan=StereoRenderPlan.Create(camera,width,height,effects.EffectiveStereo);int rows=TiledCapture.Rows(plan.Width,plan.Height,requested);
  if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(Mandelhopper.Core.OutputFolder.Prepare(parent))||string.IsNullOrWhiteSpace(name)||name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or "..")throw new ArgumentException("Existing absolute parent and plain output name required.");
  if(preset.MatchDisplayMode&&display is null)throw new ArgumentException("DM=True requires a captured viewport display profile.");
  var eyePreset=preset with{CameraEffects=effects with{Stereo=new()}};bool sampling=TiledCapture.UsesSampling(eyePreset),processing=TiledCapture.UsesProcessing(eyePreset);
  if(!processing)return RunStereoDirect(field,camera,preset,eyePreset,plan,width,height,rows,gpu,distance,parent,name,units,display,displayIdentity,token,progress);
  bool deferredAo=TiledCapture.UsesDeferredScreenSpaceAo(eyePreset);
  long pixels=(long)plan.Left.Width*plan.Left.Height+(long)plan.Right.Width*plan.Right.Height,scratch=checked(pixels*TiledCapture.TemporaryBytesPerPixel(eyePreset));string root=Path.GetPathRoot(Path.GetFullPath(parent))!;
  if(root.Length>1&&root[1]==':'){var drive=new DriveInfo(root);if(drive.IsReady&&drive.AvailableFreeSpace<scratch+(long)plan.Width*plan.Height*5)throw new IOException($"Stereo large image needs approximately {scratch:N0} temporary film bytes plus PNG output.");}
  string signature=BatchCaptureResume.Fingerprint(field,preset,distance,displayIdentity+"; GPU: "+gpu);void Verify(){token.ThrowIfCancellationRequested();if(BatchCaptureResume.Fingerprint(field,preset,distance,displayIdentity+"; GPU: "+gpu)!=signature)throw new ArgumentException("Assets/settings changed; stereo large image will not be published.");}
  var quality=FieldMarchProfile.Resolve(field,preset.March).Resolve(distance);OpenClMandelbulb? engine=null,post=null;var spools=new Dictionary<StereoEyePlan,TiledSamplingSpool>(ReferenceEqualityComparer.Instance);long completed=0;int split=height/2;
  var eyes=new[]{plan.Left,plan.Right};
  int Band(StereoEyePlan eye)=>TiledCapture.ProcessingRows(eyePreset,eye.Width,eye.Height,requested);
  try{
   Verify();var devices=OpenClMandelbulb.EnumerateGpuDevices();gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devices);if(gpu<0||gpu>=devices.Count)throw new ArgumentException("Requested GPU unavailable.");bool optics=MaterialControls.NeedsOptics(preset.Material);engine=OpenClMandelbulb.CreateDeferred(devices[gpu],null,false,optics?false:OpenClMandelbulb.CanUseKleinian4DProgram(field),optics?OpenClMandelbulb.TransmissionLayout(field)>=0:OpenClMandelbulb.CanUseAboxContinuationProgram(field),optics?OpenClMandelbulb.TransmissionLayout(field):OpenClMandelbulb.GetAboxProgramLayout(field),optics);
   double seconds=TiledCapture.SamplingTimeLimit(eyePreset);
   if(seconds>0){
    var views=eyes.Select(eye=>new TiledTimedSampling.View(eye.Width,eye.Height,Band(eye),(row,count,state)=>{
     Verify();return engine.RenderTimedSamplingStrip(field,eye.Camera,eye.Width,eye.Height,row,count,eyePreset,quality with{StereoEye=eye.NativeEye},token,state);
    })).ToArray();
    var results=TiledTimedSampling.Run(parent,seconds,views,token,fraction=>progress?.Invoke((int)(split*fraction)));
    for(int index=0;index<eyes.Length;index++)spools.Add(eyes[index],results[index]);
   }else foreach(var eye in eyes){
    int band=Band(eye);var spool=new TiledSamplingSpool(parent,eye.Width,eye.Height,sampling);spools.Add(eye,spool);
    for(int row=0;row<eye.Height;row+=band){Verify();int count=Math.Min(band,eye.Height-row);var frame=engine.RenderRawSamplingStrip(field,eye.Camera,eye.Width,eye.Height,row,count,eyePreset,quality with{StereoEye=eye.NativeEye},token);spool.Append(row,frame,token);completed+=(long)eye.Width*count;progress?.Invoke((int)(split*completed/(pixels*(deferredAo?2:1))));}
    if(deferredAo){var filtered=spool.FilterScreenSpaceAo(parent,engine,eye.Camera,eyePreset.AmbientOcclusion!,band,token,row=>progress?.Invoke((int)(split*(completed+(long)eye.Width*row)/(pixels*2))));spool.Dispose();spools[eye]=filtered;completed+=(long)eye.Width*eye.Height;}
   }
   var device=engine!.Device;engine.Dispose();engine=null;if(processing)post=OpenClMandelbulb.CreatePostProcessor(device);
   return TiledCapture.Run(camera,plan.Width,plan.Height,rows,parent,name,JsonSerializer.Serialize(new{field,preset,units,distance,gpu,displayIdentity,signature,inputWidth=width,inputHeight=height,stereoPlan=plan,temporaryFilmBytes=scratch,samplingTimeLimitSeconds=seconds,maximumCompletedSamples=sampling?eyes.Select(eye=>spools[eye].MaximumSamples).ToArray():null}),(row,count,cancel)=>{Verify();var frame=plan.ReadRows(row,count,ReadEye);Verify();return preset.MatchDisplayMode?display!(frame):frame;},token,row=>progress?.Invoke(split+(int)((long)(height-split)*row/plan.Height)));
   RenderFrame ReadEye(StereoEyePlan eye,int row,int count){
    bool flip=eyePreset.CameraEffects?.LegacyVerticalFlip==true;int source=flip?eye.Height-row-count:row,halo=processing?TiledCapture.ProcessingHalo(eyePreset,eye.Width,eye.Height):0,start=Math.Max(0,source-halo),end=Math.Min(eye.Height,source+count+halo);var frame=spools[eye].Read(start,end-start,eyePreset.CameraEffects?.MonteCarlo is{Enabled:true},token);
    if(processing)frame=post!.FinishSamplingScreenWindow(frame,eyePreset,token,eye.Height,start);frame=OpenClMandelbulb.CropSamplingWindow(frame,source-start,count);return flip?RenderFrameOrientation.FlipVertical(frame):frame;
   }
  }finally{foreach(var spool in spools.Values)spool.Dispose();post?.Dispose();engine?.Dispose();}
 }
 static TiledCaptureResult RunStereoDirect(FieldGraph field,RayCamera camera,CapturePreset preset,CapturePreset eyePreset,StereoRenderPlan plan,int width,int height,int rows,int gpu,double distance,string parent,string name,string units,Func<RenderFrame,RenderFrame>? display,string displayIdentity,CancellationToken token,Action<int>? progress){
  string signature=BatchCaptureResume.Fingerprint(field,preset,distance,displayIdentity+"; GPU: "+gpu);var quality=FieldMarchProfile.Resolve(field,preset.March).Resolve(distance);OpenClMandelbulb? engine=null;
  void Verify(){token.ThrowIfCancellationRequested();if(BatchCaptureResume.Fingerprint(field,preset,distance,displayIdentity+"; GPU: "+gpu)!=signature)throw new ArgumentException("Assets/settings changed; stereo large image will not be published.");}
  try{return TiledCapture.Run(camera,plan.Width,plan.Height,rows,parent,name,JsonSerializer.Serialize(new{field,preset,units,distance,gpu,displayIdentity,signature,inputWidth=width,inputHeight=height,stereoPlan=plan,temporaryFilmBytes=0}),(row,count,cancel)=>{Verify();var frame=plan.ReadRows(row,count,ReadEye);Verify();return preset.MatchDisplayMode?display!(frame):frame;},token,row=>progress?.Invoke((int)((long)height*row/plan.Height)));
   RenderFrame ReadEye(StereoEyePlan eye,int row,int count){
    if(engine is null){var devices=OpenClMandelbulb.EnumerateGpuDevices();gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devices);if(gpu<0||gpu>=devices.Count)throw new ArgumentException("Requested GPU unavailable.");bool optics=MaterialControls.NeedsOptics(preset.Material);engine=OpenClMandelbulb.CreateDeferred(devices[gpu],null,false,optics?false:OpenClMandelbulb.CanUseKleinian4DProgram(field),optics?OpenClMandelbulb.TransmissionLayout(field)>=0:OpenClMandelbulb.CanUseAboxContinuationProgram(field),optics?OpenClMandelbulb.TransmissionLayout(field):OpenClMandelbulb.GetAboxProgramLayout(field),optics);}
    return engine.RenderFieldStrip(field,eye.Camera,eye.Width,eye.Height,row,count,eyePreset,quality with{StereoEye=eye.NativeEye},token);
   }
  }finally{engine?.Dispose();}
 }
}
