// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 // A filter window can contain more rows than one device dispatch. Every draw
 // retains the original camera dimensions and absolute firstRow pixel address.
 private static RenderFrame SamplingRegion(int width,int fullHeight,int firstRow,int rows,Func<int,int,RenderFrame> draw){
  if(firstRow<0||rows<1||firstRow>fullHeight-rows||(long)width*rows>8388608)throw new ArgumentException("Sampling window exceeds bounded region dimensions.");
  int chunk=Math.Max(1,TiledCapture.MaximumStripPixels/width);if(rows<=chunk)return draw(firstRow,rows);
  float[] pixels=new float[checked(width*rows*8)];float[]? normals=null,throughput=null;RenderFrame? first=null;GlobalIlluminationStatistics? gi=null;TransmissionStatistics? optical=null;
  for(int y=0;y<rows;y+=chunk){int n=Math.Min(chunk,rows-y);var frame=draw(firstRow+y,n);first??=frame;int start=y*width;Array.Copy(frame.Pixels,0,pixels,start*8,frame.Pixels.Length);if(frame.SurfaceNormals is{} normal){normals??=new float[width*rows*3];Array.Copy(normal,0,normals,start*3,normal.Length);}if(frame.TransmissionDiagnostics is{} map){throughput??=new float[width*rows*4];Array.Copy(map.Throughput,0,throughput,start*4,map.Throughput.Length);}gi=GlobalIlluminationStatistics.Sum(new[]{gi,frame.GlobalIlluminationStatistics});optical=Sum(optical,frame.TransmissionStatistics);}
  return first! with{Height=rows,Pixels=pixels,SurfaceNormals=normals,TransmissionDiagnostics=throughput is null?null:new(width,rows,throughput),GlobalIlluminationStatistics=gi,TransmissionStatistics=optical};
 }
 private static TransmissionStatistics? Sum(TransmissionStatistics? a,TransmissionStatistics? b)=>a is null?b:b is null?a:new(a.InterfaceLimitPixels+b.InterfaceLimitPixels,a.InteriorStepLimitPixels+b.InteriorStepLimitPixels,a.ExteriorStepLimitPixels+b.ExteriorStepLimitPixels,a.InteriorDistanceLimitPixels+b.InteriorDistanceLimitPixels,a.InterfaceEvents+b.InterfaceEvents,a.MarchSteps+b.MarchSteps,a.RayBudgetPixels+b.RayBudgetPixels,a.UnresolvedPixels+b.UnresolvedPixels,a.ImmediateHitPixels+b.ImmediateHitPixels,a.InterfaceFailurePixels+b.InterfaceFailurePixels,a.StrongDepthLimitPixels+b.StrongDepthLimitPixels,a.DepthThroughputSum+b.DepthThroughputSum,a.RayThroughputSum+b.RayThroughputSum,a.StepThroughputSum+b.StepThroughputSum,a.InterfaceThroughputSum+b.InterfaceThroughputSum,a.ShadowLimitPixels+b.ShadowLimitPixels,a.ShadowInterfaceFailurePixels+b.ShadowInterfaceFailurePixels,a.MediumLimitPixels+b.MediumLimitPixels);
 internal RenderFrame FinishSamplingWindow(RenderFrame frame,CapturePreset preset,System.Threading.CancellationToken token)=>FinishSamplingScreenWindow(frame,preset,token,frame.Height,0);
 internal RenderFrame FinishSamplingScreenWindow(RenderFrame frame,CapturePreset preset,System.Threading.CancellationToken token,int fullHeight,int firstRow){
  bool sampling=TiledCapture.UsesSampling(preset);var film=frame.SamplingFilm;if(sampling&&film is null)throw new ArgumentException("Raw sampling film required.");int samples=frame.SamplingStatistics?.Samples??1;var primary=preset.CameraEffects?.MonteCarlo;
  if(primary is{Enabled:true}&&primary.EffectiveDenoising is{Enabled:true} denoise&&samples>=3){float[]? depth=film!.InverseDepth is{} inverse?Array.ConvertAll(inverse,v=>v>0?1/v:1e20f):null;frame=DenoiseMonteCarloFrame(frame,film.FilterVariance,film.Capped,denoise.Strength,denoise.PreserveGeometry,samples,token,depth,film.NormalMean);}
  if(MaterialControls.NeedsOptics(preset.Material)&&preset.Material?.Transmission is{Quality:2} tr&&tr.EffectiveSampling is{Enabled:true,Denoiser:>0} optical&&samples>=optical.MinimumSamples)frame=TransmissionDenoiser.Apply(frame,film!.Variance,film.Capped,optical.Denoiser,optical.PreserveGeometry,samples,token);
  frame=FinalizeSampling(frame,preset.Effects??new(),fullHeight,firstRow,sampling,token);
  if(primary is not{Enabled:true}&&preset.CameraEffects?.EffectiveDepthOfField is{Enabled:true} dof){int count=frame.Width*frame.Height;var buffer=new float[count*11];for(int i=0;i<count;i++)Array.Copy(frame.Pixels,i*8,buffer,i*11,8);for(int pass=0;pass<dof.Passes;pass++){token.ThrowIfCancellationRequested();buffer=ExecutePost("mh_dof",buffer,new float[]{frame.Width,frame.Height,(float)dof.Radius,(float)dof.Focus,(float)dof.MaximumRadius,(float)dof.BlurOpacity,dof.Hdr?1:0},count,token);}var pixels=(float[])frame.Pixels.Clone();for(int i=0;i<count;i++)Array.Copy(buffer,i*11,pixels,i*8,8);frame=frame with{Pixels=pixels};}
  return frame;
 }
 internal static RenderFrame CropSamplingWindow(RenderFrame frame,int row,int rows){if(row<0||rows<1||row>frame.Height-rows)throw new ArgumentException("Invalid sampling window crop.");var pixels=new float[checked(frame.Width*rows*8)];Array.Copy(frame.Pixels,row*frame.Width*8,pixels,0,pixels.Length);return new(frame.Width,rows,pixels);}
}


