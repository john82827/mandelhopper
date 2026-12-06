// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
namespace Mandelhopper.Core;

/// <summary>Normalized image rectangle, top-left origin; pixel bounds are half-open.</summary>
public readonly record struct RenderRegion(double U0=0,double V0=0,double U1=1,double V1=1) {
 public RenderRegion():this(0,0,1,1){}
 public (int X0,int Y0,int X1,int Y1) Pixels(RenderDataPacket data){
  data.Validate();var values=new[]{U0,V0,U1,V1};if(values.Any(x=>!double.IsFinite(x)||x<0||x>1)||U0==U1||V0==V1)throw new ArgumentException("Region needs finite coordinates in 0..1 and positive area.");
  return ((int)Math.Floor(Math.Min(U0,U1)*data.Frame.Width),(int)Math.Floor(Math.Min(V0,V1)*data.Frame.Height),Math.Min(data.Frame.Width,(int)Math.Ceiling(Math.Max(U0,U1)*data.Frame.Width)),Math.Min(data.Frame.Height,(int)Math.Ceiling(Math.Max(V0,V1)*data.Frame.Height)));
 }
}
public sealed record RenderSurfaceResult(Vector4d[] Points,Vector4d[] Colors,int[] PixelIndices,int[] Triangles,int GridColumns,int GridRows,int RejectedCells,string Units);
public sealed record RenderRegionResult(int Pixels,int Hits,double? MinimumDepth,double? MaximumDepth,double? MeanDepth,double? DepthDeviation,Vector4d? MinimumPoint,Vector4d? MaximumPoint,int NoiseSamples,double? MeanNoise,double? MaximumNoise,int? ConvergedPixels,int? RiskPixels,double[]? MeanResidual,string Units);
public static class RenderSurfaceTools {
 public const int MaximumGridVertices=262144;
 public static RenderSurfaceResult Surface(RenderDataPacket data,RenderRegion region,int stride=4,double depthJump=.05,double maximumEdge=0,CancellationToken cancellation=default){
  var (x0,y0,x1,y1)=region.Pixels(data);
  if(stride<1||stride>4096||!double.IsFinite(depthJump)||depthJump<0||depthJump>10||!double.IsFinite(maximumEdge)||maximumEdge<0)throw new ArgumentException("Stride 1..4096, depth jump 0..10, maximum edge >=0 required.");
  int[] Axis(int start,int end){var v=new List<int>();for(int i=start;i<end;i+=stride)v.Add(i);if(v[^1]!=end-1)v.Add(end-1);return v.ToArray();}
  var xs=Axis(x0,x1);var ys=Axis(y0,y1);if((long)xs.Length*ys.Length>MaximumGridVertices)throw new ArgumentException($"Grid exceeds {MaximumGridVertices} samples. Increase Stride or reduce Region; no automatic detail reduction.");
  var points=new List<Vector4d>();var colors=new List<Vector4d>();var pixels=new List<int>();var faces=new List<int>();var grid=new int[xs.Length*ys.Length];Array.Fill(grid,-1);
  for(int y=0;y<ys.Length;y++){cancellation.ThrowIfCancellationRequested();for(int x=0;x<xs.Length;x++){int i=ys[y]*data.Frame.Width+xs[x];if(!data.IsHit(i))continue;grid[y*xs.Length+x]=points.Count;points.Add(data.Position(i));pixels.Add(i);int k=i*8;colors.Add(new(data.Frame.Pixels[k],data.Frame.Pixels[k+1],data.Frame.Pixels[k+2],data.Frame.Pixels[k+3]));}}
  int rejected=0;
  bool Triangle(int a,int b,int c){var pa=points[a];var pb=points[b];var pc=points[c];var normal=Vector4d.Cross(pb-pa,pc-pa);if(!normal.IsFinite||normal.Length<=1e-20)return false;if(maximumEdge>0&&((pa-pb).Length>maximumEdge||(pb-pc).Length>maximumEdge||(pc-pa).Length>maximumEdge))return false;if(Vector4d.Dot(normal,pa-data.Camera.Eye)>0)(b,c)=(c,b);faces.Add(a);faces.Add(b);faces.Add(c);return true;}
  for(int y=0;y<ys.Length-1;y++){cancellation.ThrowIfCancellationRequested();for(int x=0;x<xs.Length-1;x++){
   int a=grid[y*xs.Length+x],b=grid[y*xs.Length+x+1],c=grid[(y+1)*xs.Length+x+1],d=grid[(y+1)*xs.Length+x];bool safe=a>=0&&b>=0&&c>=0&&d>=0;double min=double.PositiveInfinity,max=double.NegativeInfinity;
   // Inspect every source pixel inside a coarse cell: never bridge an unsampled hole.
   for(int yy=ys[y];safe&&yy<=ys[y+1];yy++)for(int xx=xs[x];xx<=xs[x+1];xx++){int i=yy*data.Frame.Width+xx;if(!data.IsHit(i)){safe=false;break;}double depth=data.Frame.Pixels[i*8+4];min=Math.Min(min,depth);max=Math.Max(max,depth);}
   if(!safe||max-min>depthJump*Math.Max(min,1e-6)){rejected++;continue;}
   int before=faces.Count;if((points[a]-points[c]).Length<=(points[b]-points[d]).Length){Triangle(a,b,c);Triangle(a,c,d);}else{Triangle(a,b,d);Triangle(b,c,d);}if(faces.Count==before)rejected++;
  }}
  return new(points.ToArray(),colors.ToArray(),pixels.ToArray(),faces.ToArray(),xs.Length,ys.Length,rejected,data.Units);
 }
 public static RenderRegionResult Inspect(RenderDataPacket data,RenderRegion region,CancellationToken cancellation=default){
  var (x0,y0,x1,y1)=region.Pixels(data);int count=(x1-x0)*(y1-y0),hits=0,noiseCount=0,converged=0,risk=0;double min=double.PositiveInfinity,max=double.NegativeInfinity,mean=0,m2=0,noiseSum=0,noiseMax=0;Vector4d lo=new(double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity),hi=new(double.NegativeInfinity,double.NegativeInfinity,double.NegativeInfinity);var residual=data.Frame.TransmissionDiagnostics is null?null:new double[4];var sampling=data.Frame.SamplingDiagnostics;
  for(int y=y0;y<y1;y++){cancellation.ThrowIfCancellationRequested();for(int x=x0;x<x1;x++){int i=y*data.Frame.Width+x;if(data.IsHit(i)){hits++;double z=data.Frame.Pixels[i*8+4],delta=z-mean;mean+=delta/hits;m2+=delta*(z-mean);min=Math.Min(min,z);max=Math.Max(max,z);var p=data.Position(i);lo=new(Math.Min(lo.X,p.X),Math.Min(lo.Y,p.Y),Math.Min(lo.Z,p.Z));hi=new(Math.Max(hi.X,p.X),Math.Max(hi.Y,p.Y),Math.Max(hi.Z,p.Z));}
   if(sampling is not null){double n=sampling.NoisePercent[i];if(double.IsFinite(n)&&n>=0){noiseCount++;noiseSum+=n;noiseMax=Math.Max(noiseMax,n);}if(sampling.Converged[i])converged++;if(sampling.PathRisk[i])risk++;}
   if(residual is not null)for(int j=0;j<4;j++)residual[j]+=data.Frame.TransmissionDiagnostics!.Throughput[i*4+j];
  }}
  if(residual is not null)for(int j=0;j<4;j++)residual[j]/=count;
  return new(count,hits,hits>0?min:null,hits>0?max:null,hits>0?mean:null,hits>0?Math.Sqrt(Math.Max(0,m2/hits)):null,hits>0?lo:null,hits>0?hi:null,noiseCount,noiseCount>0?noiseSum/noiseCount:null,noiseCount>0?noiseMax:null,sampling is null?null:converged,sampling is null?null:risk,residual,data.Units);
 }
}
