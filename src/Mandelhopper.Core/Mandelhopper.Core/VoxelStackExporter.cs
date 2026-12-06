// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
namespace Mandelhopper.Core;
public static class VoxelStackExporter {
 public static string Export(FieldVolume volume,string parent,string name,int axis=2,int first=0,int last=-1,int step=1,double iso=.001,CancellationToken cancellation=default){
  volume.Validate();VolumeInspection.Axes(axis);int slices=axis==0?volume.X:axis==1?volume.Y:volume.Z;if(last==-1)last=slices-1;if(first<0||last<first||last>=slices||step<1||step>512||!double.IsFinite(iso))throw new ArgumentException("Valid slice range, stride 1..512 and finite Iso required.");
  if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(OutputFolder.Prepare(parent))||string.IsNullOrWhiteSpace(name)||name.Length>100||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or ".."||name.EndsWith('.')||name.EndsWith(' '))throw new ArgumentException("Existing absolute parent folder and plain bundle name required.");
  cancellation.ThrowIfCancellationRequested();string staging=Path.Combine(parent,"."+name+"-"+Guid.NewGuid().ToString("N")+".tmp");Directory.CreateDirectory(staging);
  try{var files=new List<object>();for(int i=first;i<=last;i+=step){cancellation.ThrowIfCancellationRequested();var slice=VolumeInspection.Slice(volume,axis,(double)i/(slices-1),cancellation);int pixels=slice.Width*slice.Height;var mask=new float[pixels*8];var valid=new float[pixels*8];int inside=0,invalid=0;for(int p=0;p<pixels;p++){bool ok=float.IsFinite(slice.Values[p]),hit=ok&&slice.Values[p]<=iso;int k=p*8;if(hit)inside++;if(!ok)invalid++;mask[k]=mask[k+1]=mask[k+2]=hit?1:0;mask[k+3]=ok?1:0;valid[k]=valid[k+1]=valid[k+2]=ok?1:0;valid[k+3]=1;}
   string image=$"slice_{i:D4}.png",validity=$"valid_{i:D4}.png";PngWriter.Save(new(slice.Width,slice.Height,mask),Path.Combine(staging,image));cancellation.ThrowIfCancellationRequested();PngWriter.Save(new(slice.Width,slice.Height,valid),Path.Combine(staging,validity));string Hash(string file){using var stream=File.OpenRead(Path.Combine(staging,file));return Convert.ToHexString(SHA256.HashData(stream));}files.Add(new{index=i,coordinate=slice.Position,slice.Width,slice.Height,slice.Origin,slice.UExtent,slice.VExtent,inside,invalid,image,imageSHA256=Hash(image),validity,validitySHA256=Hash(validity)});
  }
  var axes=VolumeInspection.Axes(axis);var manifest=new{schema=1,format="RGBA8 PNG binary point-sample masks; inside white, outside black; invalid alpha0",interpretation="Sample lattice points, not cell-averaged voxels; not original distance values",volume.Units,volume.Minimum,volume.Maximum,volume.X,volume.Y,volume.Z,volume.Spacing,axis,uAxis=axes.U,vAxis=axes.V,rowDirection="Image rows increase in positive world V axis (top-left origin)",first,last,step,iso,files};File.WriteAllText(Path.Combine(staging,"manifest.json"),JsonSerializer.Serialize(manifest,new JsonSerializerOptions{WriteIndented=true}));
  for(int suffix=0;suffix<=10000;suffix++){cancellation.ThrowIfCancellationRequested();string dest=Path.Combine(parent,name+(suffix==0?"":"-"+suffix)+".voxel-stack");try{Directory.Move(staging,dest);return dest;}catch(IOException)when(Directory.Exists(dest)||File.Exists(dest)){}}throw new IOException("No unused stack name available.");
  }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
 }
}
