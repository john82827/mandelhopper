// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.IO;using System.Threading;using System.Text.Json;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 /// <summary>Full camera, full pixel grid, bounded output rows. No frustum crop or shader changes.</summary>
 public RenderFrame RenderFieldStrip(FieldGraph field,RayCamera camera,int width,int height,int firstRow,int rows,CapturePreset preset,PreviewQuality quality,CancellationToken token=default)=>RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,false);
 internal RenderFrame RenderRawSamplingStrip(FieldGraph field,RayCamera camera,int width,int height,int firstRow,int rows,CapturePreset preset,PreviewQuality quality,CancellationToken token)=>RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,true);
 internal RenderFrame RenderTimedSamplingStrip(FieldGraph field,RayCamera camera,int width,int height,int firstRow,int rows,CapturePreset preset,PreviewQuality quality,CancellationToken token,TiledSamplingState state)=>RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,true,state);
 private RenderFrame RenderFieldStripCore(FieldGraph field,RayCamera camera,int width,int height,int firstRow,int rows,CapturePreset preset,PreviewQuality quality,CancellationToken token,bool rawSampling,TiledSamplingState? state=null){
  if(preset.CameraEffects?.MonteCarlo is{Enabled:true,GlobalIllumination:{Enabled:true} officialGi})preset=preset with{Lighting=(preset.Lighting??new()) with{GlobalIllumination=new GlobalIlluminationControls(true,1,officialGi.Bounces,1,officialGi.RadianceLimit){OfficialMonteCarlo=true,Volumetric=officialGi.Volumetric,UseReflectance=officialGi.UseReflectance}}};
  TextureFractalizationControls.Ensure(field,preset.Material,preset.Texture);SceneMaterialControls.EnsureBindings(field,preset.Material,preset.Texture);FieldRepeatNode.EnsureRenderCompatibility(field,preset.Material,preset.Texture);MonteCarloControls.EnsureCompatibility(preset.CameraEffects,preset.Material,preset.Lighting);MonteCarloControls.EnsureVolumeCompatibility(preset.CameraEffects,preset.Fog);
  if(preset.CameraEffects?.Lens is{} lens){ProjectionLensControls.EnsureCompatibility(preset.CameraEffects,preset.Material,preset.Lighting);quality=quality with{Lens=lens};}
  quality=quality with{OfficialPixelOrigin=preset.CameraEffects?.OfficialPixelOrigin==true};
  TiledCapture.RegionRows(width,height,Math.Min(rows,128));if(rows<1||rows>128||firstRow<0||firstRow>height-rows)throw new ArgumentException("Invalid strip range.");
  // Resolve the same seeded geometry-dependent lights as normal Capture. Keep
  // the caller's preset intact so asset fingerprints still describe its inputs.
  if(preset.AuxiliaryLights?.RandomDistribution is{Enabled:true,Count:>0})preset=preset with{AuxiliaryLights=ResolveRandomLights(field,preset.AuxiliaryLights,preset.Material,preset.Texture,token)};
  if(preset.CameraEffects?.LegacyVerticalFlip==true){TiledCapture.Prepare(preset,false,out _);var normal=preset with{CameraEffects=preset.CameraEffects with{LegacyVerticalFlip=false}};if(rawSampling)return RenderFieldStripCore(field,camera,width,height,firstRow,rows,normal,quality,token,true,state);return RenderFrameOrientation.FlipVertical(RenderFieldStripCore(field,camera,width,height,height-firstRow-rows,rows,normal,quality,token,false));}
  var officialIds=OfficialIds(field);bool trans=MaterialControls.NeedsOptics(preset.Material),gi=preset.Lighting?.GlobalIllumination is{Enabled:true},visible=WantsVisibleAuxiliary(preset.AuxiliaryLights);bool exit=HasExtendedExitPolicy(field);
  if(!trans&&!gi&&WantsAlignedLighting(officialIds,quality,preset.Fog,preset.AmbientOcclusion))return GetAlignedLighting(officialIds,exit,trans,gi,visible,WantsHybridColor(preset.Coloring,preset.Material),field).RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);
  if(!hybridColorProgram&&NineHybridScene.Contains(field)&&WantsHybridColor(preset.Coloring,preset.Material))return GetHybridColorEngine(officialIds,exit,trans,gi,visible).RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);
  if(visible&&!visibleLightProgram)return GetVisibleEngine(officialIds,exit,trans,gi,NineHybridScene.Contains(field)).RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);
  if(officialIds.Length>0&&(!OfficialMatches(officialIds,exit)||transmissionProgram!=trans||giProgram!=gi))return GetOfficialEngine(officialIds,trans,gi,exit).RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);
  TiledCapture.RegionRows(width,height,Math.Min(rows,128));if(rows<1||rows>128||(long)width*rows>TiledCapture.MaximumStripPixels||firstRow<0||firstRow>height-rows)throw new ArgumentException("Invalid full-frame strip range.");
  TiledCapture.Prepare(preset,false,out _);if(quality.Interactive)throw new ArgumentException("Large image output requires settled quality.");if(!rawSampling&&TiledCapture.UsesProcessing(preset))throw new ArgumentException("Use Large Image Capture for global sampling and cross-strip filters.");
  if(!hybridColorProgram&&!visibleLightProgram&&!MaterialControls.NeedsOptics(preset.Material)&&preset.Lighting?.GlobalIllumination is not{Enabled:true}&&TryNineAboxSource(field,out var fastSource,out int fastLayout))return NineAboxEngine(fastLayout).RenderFieldStripCore(fastSource,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);
  if(NineHybridScene.Contains(field)&&(!nineHybridProgram||transmissionProgram!=MaterialControls.NeedsOptics(preset.Material)||giProgram!=(preset.Lighting?.GlobalIllumination is{Enabled:true})))return GetNineEngine(MaterialControls.NeedsOptics(preset.Material),preset.Lighting?.GlobalIllumination is{Enabled:true},field).RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);
  if(preset.Lighting?.GlobalIllumination is{Enabled:true}&&(!giProgram||transmissionProgram!=(MaterialControls.NeedsOptics(preset.Material))))return GetGiEngine(MaterialControls.NeedsOptics(preset.Material)).RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);
  if(!transmissionProgram&&MaterialControls.NeedsOptics(preset.Material)){int layout=TransmissionLayout(field);if(transmissionEngine is not null&&transmissionEngine.AboxProgramLayout!=layout){transmissionEngine.Dispose();transmissionEngine=null;}transmissionEngine??=CreateChild(()=>new OpenClMandelbulb(Device,null,false,false,layout>=0,layout,true));return transmissionEngine.RenderFieldStripCore(field,camera,width,height,firstRow,rows,preset,quality,token,rawSampling,state);}
  ValidateProgramFamily(field);var aa=(preset.CameraEffects??new()).EffectiveAntiAliasing;
  var cfx=preset.CameraEffects??new();var mat=preset.Material??new();int dispatch=Math.Clamp(16384/width,1,8);
  if(cfx.MonteCarlo is{Enabled:true}){if(!rawSampling)throw new ArgumentException("Use Large Image Capture for full-image sampling and cross-strip filters.");return RenderPrimaryMonteCarlo(field,camera,width,height,quality,preset.Background??new(),preset.Fog??FogControls.Default,mat,preset.Lighting??new(),preset.AmbientOcclusion??new(),preset.Environment??new(),preset.Texture??new(),preset.AuxiliaryLights??new(),preset.Effects??new(),preset.Coloring??new(),cfx,token,dispatch,null,firstRow,rows,true,state);}
  if(MaterialControls.NeedsOptics(mat)&&mat.Transmission is{Quality:2} tr&&tr.EffectiveSampling.Enabled){if(!rawSampling)throw new ArgumentException("Use Large Image Capture for full-image sampling and cross-strip filters.");return RenderProgressive(field,camera,width,height,quality,preset.Background??new(),preset.Fog??FogControls.Default,mat,preset.Lighting??new(),preset.AmbientOcclusion??new(),preset.Environment??new(),preset.Texture??new(),preset.AuxiliaryLights??new(),preset.Effects??new(),preset.Coloring??new(),token,dispatch,tr.EffectiveSampling,null,firstRow,rows,true,state);}
  var stripEffects=rawSampling?(preset.Effects??new()) with{HdrBlur=new(),ChromaticAberration=new()}:preset.Effects;
  RenderFrame Single(RayCamera c)=>RenderSingle(field,c,width,height,quality,preset.Background,preset.Fog,preset.Material,preset.Lighting,preset.AmbientOcclusion,preset.Environment,preset.Texture,preset.AuxiliaryLights,stripEffects,preset.Coloring,token,Math.Clamp(16384/width,1,8),firstRow:firstRow,rowCount:rows,captureAoSurface:rawSampling&&TiledCapture.UsesDeferredScreenSpaceAo(preset));
  if(!aa.Enabled)return Single(camera);
  var offsets=OfficialAaOffsets(aa.OpenClDepth);int pixels=width*rows;var sum=new double[pixels*4];var firstFive=new double[pixels*4];var range=new float[pixels*6];for(int i=0;i<pixels;i++)for(int j=0;j<3;j++){range[i*6+j]=1e30f;range[i*6+3+j]=-1e30f;}
  RenderFrame? first=null;GlobalIlluminationStatistics? giTotal=null;int n=0;
  foreach(var offset in offsets){token.ThrowIfCancellationRequested();double dx=(camera.RightExtent-camera.Left)/width*offset.X,dy=(camera.Top-camera.Bottom)/height*offset.Y;var frame=Single(camera with{Left=camera.Left+dx,RightExtent=camera.RightExtent+dx,Bottom=camera.Bottom+dy,Top=camera.Top+dy});first??=frame;giTotal=GlobalIlluminationStatistics.Sum(new[]{giTotal,frame.GlobalIlluminationStatistics});
   for(int i=0;i<pixels;i++)for(int c=0;c<4;c++){float v=frame.Pixels[i*8+c];sum[i*4+c]+=v;if(n<5){firstFive[i*4+c]+=v;if(c<3){range[i*6+c]=Math.Min(range[i*6+c],v);range[i*6+3+c]=Math.Max(range[i*6+3+c],v);}}}n++;
  }
  for(int i=0;i<pixels;i++){float spread=0;for(int c=0;c<3;c++)spread=Math.Max(spread,range[i*6+3+c]-range[i*6+c]);bool five=aa.Adaptive&&n>5&&spread<1f/n;for(int c=0;c<4;c++)first!.Pixels[i*8+c]=(float)((five?firstFive[i*4+c]:sum[i*4+c])/(five?5:n));}return first! with{GlobalIlluminationStatistics=giTotal};
 }
}
public static partial class TiledCaptureRenderer {
 public static TiledCaptureResult Run(FieldGraph field,RayCamera basis,CapturePreset preset,int width,int height,int rows,int gpu,double distance,string parent,string name,string units,Func<RenderFrame,RenderFrame>? display=null,string displayIdentity="off",CancellationToken token=default,Action<int>? progress=null,bool official=false,Action<string>? officialStatus=null){
  // Engine=Auto：原版 kernel 只能整張渲染（原版相機沒有偏軸條帶），所以在主機記憶體允許的大小內（≤ 2500 萬像素）整張用原版 2.34 kernel
  if(official){
   if((long)width*height>25_000_000)officialStatus?.Invoke("⟦Mandelhopper engine (official kernel full-frame limit is 25 megapixels)‖Mandelhopper 引擎（原版 kernel 整張渲染上限 2500 萬像素）⟧");
   else{
    var prepared=OfficialKernelPreset.Prepare(field,preset,distance,out var notes);var table=OfficialKernelRenderer.ComposeParameters(field,prepared,out string? why);
    var fitted=TiledCapture.FitCamera(basis,width,height);
    var mapped=table is null?null:OfficialKernelCamera.FromRayCamera(fitted,table,out why);
    if(table is null||mapped is null)officialStatus?.Invoke(Mandelhopper.Core.Bilingual.T("Mandelhopper engine (official kernel cannot express: " + why + ")", "Mandelhopper 引擎（原版 kernel 無法表達：" + why + "）"));
    else{
     officialStatus?.Invoke("⟦Official 2.34 kernel (Engine=Auto)‖原版 2.34 kernel（Engine=Auto）⟧"+(notes.Count>0?"\n" + Mandelhopper.Core.Bilingual.T("Not applied", "不使用") + ":\n- " + string.Join("\n- ", notes):""));
     var devices=OpenClMandelbulb.EnumerateGpuDevices();gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devices);if(gpu<0||gpu>=devices.Count)throw new ArgumentException("Requested GPU unavailable.");
     using var renderer=new OfficialKernelRenderer(devices[gpu]);using var scene=OfficialKernelRenderer.Prepare(table,width,height,mapped.ForCapture());
     var (frame,_)=renderer.Render(scene,new OfficialKernelRenderOptions{Work=(done,total,_)=>progress?.Invoke((int)Math.Min(height,(long)height*done/Math.Max(1,total)))},token);
     frame=OfficialKernelRenderer.WithWorldFromDepth(frame,fitted,OfficialKernelPreset.BackgroundOpacity(preset));
     if(preset.MatchDisplayMode&&display is not null)frame=display(frame);
     var output=CaptureOutput.Write(frame,fitted,units,Path.Combine(parent,name+".png"),false,token);
     progress?.Invoke(height);
     return new TiledCaptureResult(parent,output.PngPath,"");
    }
   }
  }

  field.Validate();TiledCapture.Prepare(preset,false,out _);if(preset.CameraEffects?.EffectiveStereo.Enabled==true)return RunStereo(field,basis,preset,width,height,rows,gpu,distance,parent,name,units,display,displayIdentity,token,progress);var camera=TiledCapture.FitCamera(basis,width,height);var q=FieldMarchProfile.Resolve(field,preset.March).Resolve(distance);
  if(preset.MatchDisplayMode&&display is null)throw new ArgumentException("DM=True requires a captured viewport display profile.");
  string signature=BatchCaptureResume.Fingerprint(field,preset,distance,displayIdentity+"; GPU: "+gpu);OpenClMandelbulb? engine=null,post=null;TiledSamplingSpool? spool=null;bool sampling=TiledCapture.UsesSampling(preset),processing=TiledCapture.UsesProcessing(preset);int stripRows=processing?TiledCapture.ProcessingRows(preset,width,height,rows):TiledCapture.Rows(width,height,rows);
  void Verify(){if(BatchCaptureResume.Fingerprint(field,preset,distance,displayIdentity+"; GPU: "+gpu)!=signature)throw new ArgumentException("Assets/settings changed; large image will not be published.");}
  void EnsureEngine(){if(engine is not null)return;var devices=OpenClMandelbulb.EnumerateGpuDevices();gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devices);if(gpu<0||gpu>=devices.Count)throw new ArgumentException("Requested GPU unavailable.");bool t=MaterialControls.NeedsOptics(preset.Material);engine=OpenClMandelbulb.CreateDeferred(devices[gpu],null,false,t?false:OpenClMandelbulb.CanUseKleinian4DProgram(field),t?OpenClMandelbulb.TransmissionLayout(field)>=0:OpenClMandelbulb.CanUseAboxContinuationProgram(field),t?OpenClMandelbulb.TransmissionLayout(field):OpenClMandelbulb.GetAboxProgramLayout(field),t);}
  try{
   if(processing){
    if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(Mandelhopper.Core.OutputFolder.Prepare(parent))||string.IsNullOrWhiteSpace(name)||name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or "..")throw new ArgumentException("Existing absolute parent and plain output name required.");
    long scratchBytes=checked((long)width*height*TiledCapture.TemporaryBytesPerPixel(preset));string root=Path.GetPathRoot(Path.GetFullPath(parent))!;if(root.Length>1&&root[1]==':'){var drive=new DriveInfo(root);if(drive.IsReady&&drive.AvailableFreeSpace<scratchBytes+(long)width*height*5)throw new IOException($"Large image processing needs approximately {scratchBytes:N0} bytes of temporary film space plus PNG output.");}
    double seconds=TiledCapture.SamplingTimeLimit(preset);
    token.ThrowIfCancellationRequested();EnsureEngine();
    if(seconds>0){
     var view=new TiledTimedSampling.View(width,height,stripRows,(row,count,state)=>{
      Verify();return engine!.RenderTimedSamplingStrip(field,camera,width,height,row,count,preset,q,token,state);
     });
     spool=TiledTimedSampling.Run(parent,seconds,[view],token,fraction=>progress?.Invoke((int)(height*.5*fraction)))[0];
    }else{
     bool deferredAo=TiledCapture.UsesDeferredScreenSpaceAo(preset);
     spool=new(parent,width,height,sampling);
     for(int row=0;row<height;row+=stripRows){token.ThrowIfCancellationRequested();Verify();int count=Math.Min(stripRows,height-row);var raw=engine!.RenderRawSamplingStrip(field,camera,width,height,row,count,preset,q,token);spool.Append(row,raw,token);progress?.Invoke((row+count)/(deferredAo?4:2));}
     if(deferredAo){var filtered=spool.FilterScreenSpaceAo(parent,engine!,camera,preset.AmbientOcclusion!,stripRows,token,row=>progress?.Invoke((height+row)/4));spool.Dispose();spool=filtered;}
    }
    token.ThrowIfCancellationRequested();var device=engine!.Device;engine.Dispose();engine=null;post=OpenClMandelbulb.CreatePostProcessor(device);
   }
   return TiledCapture.Run(camera,width,height,stripRows,parent,name,JsonSerializer.Serialize(new{field,preset,units,distance,gpu,displayIdentity,signature,requestedRows=rows,samplingFilm=processing?"disk-backed film; cross-strip filters":"off",samplingTimeLimitSeconds=TiledCapture.SamplingTimeLimit(preset),maximumCompletedSamples=sampling?spool?.MaximumSamples:null}),(row,count,cancel)=>{
    cancel.ThrowIfCancellationRequested();Verify();RenderFrame frame;
    if(spool is not null){bool flip=preset.CameraEffects?.LegacyVerticalFlip==true;int sourceRow=flip?height-row-count:row,halo=TiledCapture.ProcessingHalo(preset,width,height),start=Math.Max(0,sourceRow-halo),end=Math.Min(height,sourceRow+count+halo);var window=spool.Read(start,end-start,preset.CameraEffects?.MonteCarlo is{Enabled:true},cancel);window=post!.FinishSamplingScreenWindow(window,preset,cancel,height,start);frame=OpenClMandelbulb.CropSamplingWindow(window,sourceRow-start,count);if(flip)frame=RenderFrameOrientation.FlipVertical(frame);}
    else{EnsureEngine();frame=engine!.RenderFieldStrip(field,camera,width,height,row,count,preset,q,cancel);}
    Verify();return preset.MatchDisplayMode?display!(frame):frame;
   },token,processing?row=>progress?.Invoke(height/2+(row+1)/2):progress);
  }finally{spool?.Dispose();post?.Dispose();engine?.Dispose();}
 }
}




