// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.IO;using System.Security.Cryptography;using System.Text.Json;using System.Threading;
namespace Mandelhopper.Core;
public sealed record TiledCaptureResult(string Folder,string Image,string Manifest);
public static class TiledCapture {
 public static bool UsesSampling(CapturePreset p)=>p.CameraEffects?.MonteCarlo is{Enabled:true}||MaterialControls.NeedsOptics(p.Material)&&p.Material?.Transmission is{Quality:2} t&&t.EffectiveSampling.Enabled;
 public static int SamplingHalo(CapturePreset p){int halo=p.CameraEffects?.MonteCarlo is{Enabled:true} mc&&mc.EffectiveDenoising.Enabled?47:0;if(MaterialControls.NeedsOptics(p.Material)&&p.Material?.Transmission is{Quality:2} tr&&tr.EffectiveSampling is{Enabled:true,Denoiser:>0})halo+=37;return halo;}
 public static bool UsesDeferredScreenSpaceAo(CapturePreset p)=>p.AmbientOcclusion is {Enabled:true,Mode:AmbientOcclusionMode.ScreenSpace}&&!UsesSampling(p)&&p.CameraEffects?.EffectiveAntiAliasing.Enabled!=true;
 public static bool UsesProcessing(CapturePreset p)=>UsesSampling(p)||UsesDeferredScreenSpaceAo(p)||p.Effects?.EffectiveHdrBlur.Enabled==true||p.Effects?.EffectiveChromaticAberration.Enabled==true||p.CameraEffects?.EffectiveDepthOfField.Enabled==true;
 public static double SamplingTimeLimit(CapturePreset p){
  var material=p.Material??new();
  if(p.CameraEffects?.MonteCarlo is {Enabled:true} primary)return UnifiedSamplingPlan.Create(primary,material).Primary.TimeLimitSeconds;
  return MaterialControls.NeedsOptics(material)&&material.Transmission is{Quality:2} transmission&&transmission.EffectiveSampling.Enabled?transmission.EffectiveSampling.TimeLimitSeconds:0;
 }
 public static int TemporaryBytesPerPixel(CapturePreset p)=>UsesSampling(p)?SamplingTimeLimit(p)>0?176:72:UsesDeferredScreenSpaceAo(p)?76:32;
 public static int ProcessingHalo(CapturePreset p,int width,int height){RegionRows(width,height,1);double halo=SamplingHalo(p);var fx=p.Effects??new();if(fx.EffectiveHdrBlur is{Enabled:true} hdr)halo+=Math.Ceiling(hdr.Radius*(width+(double)height)*.001)+1;if(fx.EffectiveChromaticAberration is{Enabled:true} ca){double r=Math.Sqrt(.25+.25*height*(double)height/width/width);halo+=Math.Ceiling(Math.Max(Math.Max(ca.Radius,.707)*width*.002*r,.1)+Math.Max(ca.Intensity*r*width*.007,.1))+2;}if(p.CameraEffects?.MonteCarlo is not{Enabled:true}&&p.CameraEffects?.EffectiveDepthOfField is{Enabled:true} dof)halo+=(Math.Ceiling(dof.MaximumRadius)+1)*dof.Passes;return checked((int)Math.Min(halo,height));}
 public static int ProcessingRows(CapturePreset p,int width,int height,int requested){int rows=RegionRows(width,height,requested),halo=ProcessingHalo(p,width,height);if((long)width*Math.Min(height,rows+2*halo)<=16777216)return rows;int available=16777216/width-2*halo;if(available<1)throw new ArgumentException("Large Image filter neighborhood exceeds the 16-million-pixel working window. Reduce filter Radius/Maximum Radius/Passes or output width.");return Math.Min(rows,available);}
 public const int MaximumStripPixels=262144;
 public static int Rows(int width,int height,int requested){if(width<16||height<16)throw new ArgumentException("Large image dimensions16..32768 required.");return RegionRows(width,height,requested);}
 public static int RegionRows(int width,int height,int requested){if(width<1||height<1||width>32768||height>32768||requested<1||requested>128)throw new ArgumentException("Image region dimensions1..32768; strip rows1..128 required.");return Math.Min(requested,MaximumStripPixels/width);}
 public static RayCamera FitCamera(RayCamera camera,int width,int height){Rows(width,height,1);camera.Validate();double center=(camera.Left+camera.RightExtent)/2,half=(camera.Top-camera.Bottom)*width/height/2;return camera with{Left=center-half,RightExtent=center+half};}
 public static CapturePreset Prepare(CapturePreset p,bool compatible,out string changes){
  (p.AmbientOcclusion??new()).Validate();(p.Effects??new()).Validate();(p.CameraEffects??new()).Validate();(p.Material??new()).Validate();
  SamplingTimeLimit(p);
  changes="No incompatible effects enabled.";
  return p;
 }
 public static TiledCaptureResult Run(RayCamera camera,int width,int height,int requested,string parent,string name,string description,Func<int,int,CancellationToken,RenderFrame> render,CancellationToken token=default,Action<int>? progress=null){
  int rows=Rows(width,height,requested);camera.Validate();if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(OutputFolder.Prepare(parent))||string.IsNullOrWhiteSpace(name)||name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or "..")throw new ArgumentException("Existing absolute parent and plain output name required.");
  token.ThrowIfCancellationRequested();FileStream? lease=null;string folder="";
  for(int i=0;i<10000;i++){string candidate=Path.Combine(parent,name+(i==0?"":"-"+i.ToString("D3"))+".tiled");if(Directory.Exists(candidate)||File.Exists(candidate))continue;try{lease=new FileStream(candidate+".lock",FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);}catch(IOException)when(File.Exists(candidate+".lock")){continue;}if(Directory.Exists(candidate)||File.Exists(candidate)){lease.Dispose();lease=null;continue;}folder=candidate;break;}
  if(lease is null)throw new IOException("Unable to reserve large image output.");
  using(lease){string id=Guid.NewGuid().ToString("N"),marker=Path.Combine(folder,".incomplete"),temp=Path.Combine(folder,".image-"+id+".partial.png"),meta=Path.Combine(folder,".manifest-"+id+".partial.json"),image=Path.Combine(folder,"image.png"),manifest=Path.Combine(folder,"manifest.json"),probe=Path.Combine(folder,".probe-"+id);bool owned=false,complete=false,imageOwned=false;string phase="create output";
   void Retry(Action action){for(int i=0;;i++){token.ThrowIfCancellationRequested();try{action();return;}catch(Exception e)when(i<5&&(e is IOException or UnauthorizedAccessException)&&((e.HResult&0xffff)is 5 or 32 or 33)){if(token.WaitHandle.WaitOne(100*(i+1)))token.ThrowIfCancellationRequested();}}}
   try{Directory.CreateDirectory(folder);owned=true;File.WriteAllText(marker,"Incomplete large image. Only manifest.json marks a completed export.");phase="write preflight";using(var p=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None)){p.WriteByte(0);p.Flush(true);}Retry(()=>File.Delete(probe));phase="render/write strips";
    PngStripWriter.Save(temp,width,height,rows,(row,count)=>render(row,count,token),token,progress);token.ThrowIfCancellationRequested();phase="hash image";string hash;using(var s=File.OpenRead(temp))hash=Convert.ToHexString(SHA256.HashData(s));
    File.WriteAllText(meta,JsonSerializer.Serialize(new{format="mandelhopper.tiled",version=1,width,height,requestedRows=requested,effectiveRows=rows,strips=(height+rows-1)/rows,camera,description,image="image.png",sha256=hash,note="RGBA8 PNG streamed in horizontal strips at full-frame coordinates. No raw render data / resume; manifest committed last."},new JsonSerializerOptions{WriteIndented=true}));phase="commit image";Retry(()=>File.Move(temp,image));imageOwned=true;phase="commit manifest";Retry(()=>File.Move(meta,manifest));complete=true;try{File.Delete(marker);}catch(IOException){}catch(UnauthorizedAccessException){}return new(folder,image,manifest);
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException){throw new IOException($"Large image failed during {phase} at '{folder}': {e.Message}",e);}
   finally{if(owned&&!complete){foreach(string path in new[]{probe,temp,meta,marker})try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}if(imageOwned)try{File.Delete(image);}catch(IOException){}catch(UnauthorizedAccessException){}try{Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}}}
  }
 }
}
