// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Threading;
namespace Mandelhopper.Core;

public sealed record FieldVolume(Vector4d Minimum,Vector4d Maximum,int X,int Y,int Z,float[] Distances,string Units="Model units") {
 public const int MaximumSamples=2097152;
 public static int ValidateGrid(Vector4d min,Vector4d max,int x,int y,int z){
  if(!min.IsFinite||!max.IsFinite||min.W!=0||max.W!=0||max.X<=min.X||max.Y<=min.Y||max.Z<=min.Z||!double.IsFinite(max.X-min.X)||!double.IsFinite(max.Y-min.Y)||!double.IsFinite(max.Z-min.Z)||x<2||y<2||z<2||x>512||y>512||z>512)throw new ArgumentException("Positive axis-aligned bounds and 2..512 samples on each axis required.");
  long count=(long)x*y*z;if(count>MaximumSamples)throw new ArgumentException($"Volume exceeds {MaximumSamples} samples. Reduce grid resolution; it is never silently reduced.");return (int)count;
 }
 public void Validate(){if(Distances is null||Distances.Length!=ValidateGrid(Minimum,Maximum,X,Y,Z))throw new ArgumentException("Volume dimensions do not match distance data.");}
 public Vector4d Position(int index){int x=index%X,y=index/X%Y,z=index/(X*Y);return new(Minimum.X+(Maximum.X-Minimum.X)*x/(X-1),Minimum.Y+(Maximum.Y-Minimum.Y)*y/(Y-1),Minimum.Z+(Maximum.Z-Minimum.Z)*z/(Z-1));}
 public Vector4d Spacing=>new((Maximum.X-Minimum.X)/(X-1),(Maximum.Y-Minimum.Y)/(Y-1),(Maximum.Z-Minimum.Z)/(Z-1));
 public int InvalidSamples=>Distances.Count(v=>!float.IsFinite(v));
}
public sealed record VolumeMeshData(Vector4d[] Vertices,int[] Triangles,int RejectedCells,int BoundaryInsideSamples,double IsoValue);

/// <summary>Six conforming tetrahedra per cube. Shared intersection vertices retain watertight topology when the sampled level set is interior and finite.</summary>
public static class VolumeMesher {
 public static VolumeMeshData Build(FieldVolume volume,double iso=.001,CancellationToken cancellation=default,int triangleLimit=1000000){
  volume.Validate();if(!double.IsFinite(iso)||triangleLimit<1||triangleLimit>1000000)throw new ArgumentException("Finite iso value and triangle limit 1..1000000 required.");
  var points=new System.Collections.Generic.List<Vector4d>();var faces=new System.Collections.Generic.List<int>();var edges=new System.Collections.Generic.Dictionary<(int,int),int>();int rejected=0,boundary=0;
  int[][] tetra={new[]{0,1,2,6},new[]{0,2,3,6},new[]{0,3,7,6},new[]{0,7,4,6},new[]{0,4,5,6},new[]{0,5,1,6}};
  int Vertex(int a,int b){double va=volume.Distances[a],vb=volume.Distances[b];if(va==iso)b=a;else if(vb==iso)a=b;if(a>b)(a,b)=(b,a);var key=(a,b);if(edges.TryGetValue(key,out int old))return old;double t=a==b?0:Math.Clamp((iso-volume.Distances[a])/((double)volume.Distances[b]-volume.Distances[a]),0,1);var p=volume.Position(a)+(volume.Position(b)-volume.Position(a))*t;int n=points.Count;points.Add(p);edges.Add(key,n);return n;}
  void Face(int a,int b,int c,Vector4d outward){if(a==b||b==c||a==c)return;var n=Vector4d.Cross(points[b]-points[a],points[c]-points[a]);if(!n.IsFinite||n.Length==0)return;if(faces.Count/3>=triangleLimit)throw new ArgumentException("Mesh triangle limit exceeded (maximum 1000000). Reduce resolution or crop bounds; no partial mesh is published.");if(Vector4d.Dot(n,outward)<0)(b,c)=(c,b);faces.Add(a);faces.Add(b);faces.Add(c);}
  for(int z=0;z<volume.Z;z++){cancellation.ThrowIfCancellationRequested();for(int y=0;y<volume.Y;y++)for(int x=0;x<volume.X;x++){int i=(z*volume.Y+y)*volume.X+x;if((x==0||y==0||z==0||x==volume.X-1||y==volume.Y-1||z==volume.Z-1)&&volume.Distances[i]<=iso)boundary++;}}
  var cube=new int[8];var inside=new int[4];var outside=new int[4];
  for(int z=0;z<volume.Z-1;z++){cancellation.ThrowIfCancellationRequested();for(int y=0;y<volume.Y-1;y++)for(int x=0;x<volume.X-1;x++){
   int i=(z*volume.Y+y)*volume.X+x,xy=volume.X*volume.Y;cube[0]=i;cube[1]=i+1;cube[2]=i+volume.X+1;cube[3]=i+volume.X;cube[4]=i+xy;cube[5]=i+xy+1;cube[6]=i+xy+volume.X+1;cube[7]=i+xy+volume.X;
   bool valid=true;foreach(int v in cube)if(!float.IsFinite(volume.Distances[v])){valid=false;break;}if(!valid){rejected++;continue;}
   foreach(var t in tetra){int ni=0,no=0;var ci=new Vector4d();var co=new Vector4d();foreach(int v in t){int j=cube[v];if(volume.Distances[j]<=iso){inside[ni++]=j;ci+=volume.Position(j);}else{outside[no++]=j;co+=volume.Position(j);}}if(ni==0||no==0)continue;var outward=co*(1.0/no)-ci*(1.0/ni);
    if(ni==1)Face(Vertex(inside[0],outside[0]),Vertex(inside[0],outside[1]),Vertex(inside[0],outside[2]),outward);
    else if(ni==3)Face(Vertex(outside[0],inside[0]),Vertex(outside[0],inside[1]),Vertex(outside[0],inside[2]),outward);
    else{int a=Vertex(inside[0],outside[0]),b=Vertex(inside[0],outside[1]),c=Vertex(inside[1],outside[1]),d=Vertex(inside[1],outside[0]);Face(a,b,c,outward);Face(a,c,d,outward);}
   }
  }}
  return new(points.ToArray(),faces.ToArray(),rejected,boundary,iso);
 }
}
