// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
namespace Mandelhopper.Core;
public sealed record VolumePointSample(bool WithinBounds,bool Valid,double Distance,bool Inside,Vector4d Gradient,bool HasGradient);
public sealed record VolumeSlice(int Axis,int UAxis,int VAxis,double Position,int Width,int Height,Vector4d Origin,Vector4d UExtent,Vector4d VExtent,float[] Values);
public sealed record VolumeContours(VolumeSlice Slice,Vector4d[][] Paths,int InvalidCells,int BranchNodes);
public static class VolumeInspection {
 public static VolumePointSample Query(FieldVolume volume,Vector4d point,double iso=.001){
  volume.Validate();if(!double.IsFinite(iso))throw new ArgumentException("Finite Iso required.");
  if(!point.IsFinite||point.W!=0||point.X<volume.Minimum.X||point.Y<volume.Minimum.Y||point.Z<volume.Minimum.Z||point.X>volume.Maximum.X||point.Y>volume.Maximum.Y||point.Z>volume.Maximum.Z)return new(false,false,double.NaN,false,default,false);
  var s=volume.Spacing;var q=point-volume.Minimum;double gx=q.X/s.X,gy=q.Y/s.Y,gz=q.Z/s.Z;int x=Math.Clamp((int)Math.Floor(gx),0,volume.X-2),y=Math.Clamp((int)Math.Floor(gy),0,volume.Y-2),z=Math.Clamp((int)Math.Floor(gz),0,volume.Z-2);double tx=Math.Clamp(gx-x,0,1),ty=Math.Clamp(gy-y,0,1),tz=Math.Clamp(gz-z,0,1),distance=0,dx=0,dy=0,dz=0;bool gradient=true;
  for(int k=0;k<2;k++)for(int j=0;j<2;j++)for(int i=0;i<2;i++){double value=volume.Distances[((z+k)*volume.Y+y+j)*volume.X+x+i],wx=i==0?1-tx:tx,wy=j==0?1-ty:ty,wz=k==0?1-tz:tz,w=wx*wy*wz;if(!double.IsFinite(value)){if(w>0)return new(true,false,double.NaN,false,default,false);gradient=false;continue;}distance+=w*value;dx+=(i==0?-1:1)*wy*wz*value/s.X;dy+=(j==0?-1:1)*wx*wz*value/s.Y;dz+=(k==0?-1:1)*wx*wy*value/s.Z;}
  var g=new Vector4d(dx,dy,dz);return new(true,true,distance,distance<=iso,g,gradient&&g.IsFinite);
 }
 public static (int U,int V,int N) Axes(int axis)=>axis switch{0=>(1,2,0),1=>(2,0,1),2=>(0,1,2),_=>throw new ArgumentException("Axis must be 0 X, 1 Y or 2 Z.")};
 public static VolumeSlice Slice(FieldVolume volume,int axis,double t,CancellationToken cancellation=default){
  volume.Validate();if(!double.IsFinite(t)||t<0||t>1)throw new ArgumentException("Slice position T must be finite in 0..1.");var (u,v,n)=Axes(axis);int[] sizes={volume.X,volume.Y,volume.Z};double[] min={volume.Minimum.X,volume.Minimum.Y,volume.Minimum.Z},max={volume.Maximum.X,volume.Maximum.Y,volume.Maximum.Z};int width=sizes[u],height=sizes[v];double f=t*(sizes[n]-1);if(Math.Abs(f-Math.Round(f))<1e-12)f=Math.Round(f);int lo=Math.Min(sizes[n]-2,(int)Math.Floor(f));double a=f-lo;var values=new float[width*height];var index=new int[3];
  for(int y=0;y<height;y++){cancellation.ThrowIfCancellationRequested();index[v]=y;for(int x=0;x<width;x++){index[u]=x;index[n]=lo;float b=volume.Distances[(index[2]*volume.Y+index[1])*volume.X+index[0]];index[n]=lo+1;float c=volume.Distances[(index[2]*volume.Y+index[1])*volume.X+index[0]];values[y*width+x]=a==0?b:a==1?c:(float)((1-a)*b+a*c);}}
  var origin=(double[])min.Clone();origin[n]=min[n]+t*(max[n]-min[n]);var ue=new double[3];var ve=new double[3];ue[u]=max[u]-min[u];ve[v]=max[v]-min[v];return new(axis,u,v,origin[n],width,height,new(origin[0],origin[1],origin[2]),new(ue[0],ue[1],ue[2]),new(ve[0],ve[1],ve[2]),values);
 }
 public static VolumeContours Section(FieldVolume volume,int axis,double t,double iso=.001,CancellationToken cancellation=default){
  if(!double.IsFinite(iso))throw new ArgumentException("Finite Iso required.");var slice=Slice(volume,axis,t,cancellation);var nodes=new List<Vector4d>();var edges=new Dictionary<(int,int),int>();var segments=new List<(int A,int B)>();var unique=new HashSet<(int,int)>();int invalid=0;
  Vector4d Point(int i)=>slice.Origin+slice.UExtent*((double)(i%slice.Width)/(slice.Width-1))+slice.VExtent*((double)(i/slice.Width)/(slice.Height-1));
  int Node(int a,int b){double va=slice.Values[a],vb=slice.Values[b];if(va==iso)b=a;else if(vb==iso)a=b;if(a>b)(a,b)=(b,a);if(edges.TryGetValue((a,b),out int old))return old;double f=a==b?0:Math.Clamp((iso-slice.Values[a])/((double)slice.Values[b]-slice.Values[a]),0,1);int key=nodes.Count;nodes.Add(Point(a)+(Point(b)-Point(a))*f);edges.Add((a,b),key);return key;}
  void Triangle(int a,int b,int c){Span<int> ids=stackalloc int[3]{a,b,c};Span<int> cuts=stackalloc int[3];int count=0;for(int i=0;i<3;i++){int j=(i+1)%3;if((slice.Values[ids[i]]<=iso)!=(slice.Values[ids[j]]<=iso))cuts[count++]=Node(ids[i],ids[j]);}if(count==2&&cuts[0]!=cuts[1]){int x=cuts[0],y=cuts[1];if(x>y)(x,y)=(y,x);if(unique.Add((x,y)))segments.Add((x,y));}}
  for(int y=0;y<slice.Height-1;y++){cancellation.ThrowIfCancellationRequested();for(int x=0;x<slice.Width-1;x++){int a=y*slice.Width+x,b=a+1,c=a+slice.Width+1,d=a+slice.Width;if(!float.IsFinite(slice.Values[a])||!float.IsFinite(slice.Values[b])||!float.IsFinite(slice.Values[c])||!float.IsFinite(slice.Values[d])){invalid++;continue;}Triangle(a,b,c);Triangle(a,c,d);}}
  var links=Enumerable.Range(0,nodes.Count).Select(_=>new List<int>()).ToArray();for(int i=0;i<segments.Count;i++){links[segments[i].A].Add(i);links[segments[i].B].Add(i);}var used=new bool[segments.Count];var paths=new List<Vector4d[]>();
  void Trace(int start,int first){var chain=new List<Vector4d>{nodes[start]};int node=start,edge=first;while(!used[edge]){used[edge]=true;var segment=segments[edge];node=segment.A==node?segment.B:segment.A;chain.Add(nodes[node]);if(node==start||links[node].Count!=2)break;edge=links[node][0]==edge?links[node][1]:links[node][0];}if(chain.Count>1)paths.Add(chain.ToArray());}
  for(int node=0;node<links.Length;node++){if((node&4095)==0)cancellation.ThrowIfCancellationRequested();if(links[node].Count!=2)foreach(int edge in links[node])if(!used[edge])Trace(node,edge);}for(int i=0;i<segments.Count;i++)if(!used[i])Trace(segments[i].A,i);
  return new(slice,paths.ToArray(),invalid,links.Count(p=>p.Count>2));
 }
}
