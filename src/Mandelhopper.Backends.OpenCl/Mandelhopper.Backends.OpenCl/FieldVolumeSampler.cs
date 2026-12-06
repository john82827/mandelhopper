// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Threading;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public static class FieldVolumeSampler {
 public static FieldVolume Sample(OpenClMandelbulb gpu,FieldGraph field,Vector4d minimum,Vector4d maximum,int x,int y,int z,string units,CancellationToken cancellation=default){
  field.Validate();int count=FieldVolume.ValidateGrid(minimum,maximum,x,y,z);if(!float.IsFinite((float)minimum.X)||!float.IsFinite((float)minimum.Y)||!float.IsFinite((float)minimum.Z)||!float.IsFinite((float)maximum.X)||!float.IsFinite((float)maximum.Y)||!float.IsFinite((float)maximum.Z))throw new ArgumentException("Bounds exceed GPU float range.");
  bool Resolved(double a,double b,int n)=> (float)a!=(float)(a+(b-a)/(n-1))&&(float)b!=(float)(b-(b-a)/(n-1));if(!Resolved(minimum.X,maximum.X,x)||!Resolved(minimum.Y,maximum.Y,y)||!Resolved(minimum.Z,maximum.Z,z))throw new ArgumentException("Grid spacing is below GPU float precision at these bounds. Move closer to origin or enlarge spacing.");
  var volume=new FieldVolume(minimum,maximum,x,y,z,new float[count],units);
  for(int start=0;start<count;start+=2048){cancellation.ThrowIfCancellationRequested();int size=Math.Min(2048,count-start);var points=new Vector4d[size];for(int i=0;i<size;i++)points[i]=volume.Position(start+i);var samples=gpu.EvaluateFieldGraph(points,field);for(int i=0;i<size;i++)volume.Distances[start+i]=(float)samples[i].Distance;}
  cancellation.ThrowIfCancellationRequested();return volume;
 }
}
