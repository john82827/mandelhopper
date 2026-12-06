// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
namespace Mandelhopper.Core;
public static class FieldVolumeStore {
 sealed record Manifest(int Schema,string Layout,string Units,Vector4d Minimum,Vector4d Maximum,int X,int Y,int Z,int Bytes,string SHA256);
 public static string Export(FieldVolume volume,string parent,string name,CancellationToken cancellation=default){
  volume.Validate();if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(OutputFolder.Prepare(parent))||string.IsNullOrWhiteSpace(name)||name.Length>100||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or ".."||name.EndsWith('.')||name.EndsWith(' '))throw new ArgumentException("Existing absolute parent folder and plain nonempty bundle name required.");
  cancellation.ThrowIfCancellationRequested();string staging=Path.Combine(parent,"."+name+"-"+Guid.NewGuid().ToString("N")+".tmp");Directory.CreateDirectory(staging);
  try{string data=Path.Combine(staging,"distance.f32");using(var stream=new FileStream(data,FileMode.CreateNew,FileAccess.Write)){using var w=new BinaryWriter(stream);for(int i=0;i<volume.Distances.Length;i++){if((i&4095)==0)cancellation.ThrowIfCancellationRequested();w.Write(volume.Distances[i]);}}
   string hash;using(var s=File.OpenRead(data))hash=Convert.ToHexString(SHA256.HashData(s));var m=new Manifest(1,"float32 little-endian; x fastest, then y, then z",volume.Units,volume.Minimum,volume.Maximum,volume.X,volume.Y,volume.Z,checked(volume.Distances.Length*4),hash);File.WriteAllText(Path.Combine(staging,"manifest.json"),JsonSerializer.Serialize(m,new JsonSerializerOptions{WriteIndented=true}));
   for(int suffix=0;suffix<=10000;suffix++){cancellation.ThrowIfCancellationRequested();string dest=Path.Combine(parent,name+(suffix==0?"":"-"+suffix)+".field-volume");try{Directory.Move(staging,dest);return dest;}catch(IOException)when(Directory.Exists(dest)||File.Exists(dest)){}}
   throw new IOException("No unused bundle name available.");
  }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
 }
 public static FieldVolume Load(string folder,CancellationToken cancellation=default){
  if(!Path.IsPathFullyQualified(folder)||!Directory.Exists(folder))throw new ArgumentException("Existing absolute .field-volume folder required.");string manifest=Path.Combine(folder,"manifest.json");if(new FileInfo(manifest).Length>65536)throw new ArgumentException("Volume manifest too large.");cancellation.ThrowIfCancellationRequested();var m=JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifest))??throw new ArgumentException("Invalid manifest.");int count=FieldVolume.ValidateGrid(m.Minimum,m.Maximum,m.X,m.Y,m.Z);if(m.Schema!=1||m.Layout!="float32 little-endian; x fastest, then y, then z"||m.Bytes!=checked(count*4))throw new ArgumentException("Unsupported volume format or dimensions.");string path=Path.Combine(folder,"distance.f32");if(new FileInfo(path).Length!=m.Bytes)throw new ArgumentException("Volume byte length mismatch.");using(var s=File.OpenRead(path))if(!string.Equals(Convert.ToHexString(SHA256.HashData(s)),m.SHA256,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Volume checksum mismatch.");
  var values=new float[count];using(var s=File.OpenRead(path)){using var reader=new BinaryReader(s);for(int i=0;i<count;i++){if((i&4095)==0)cancellation.ThrowIfCancellationRequested();values[i]=reader.ReadSingle();}}var volume=new FieldVolume(m.Minimum,m.Maximum,m.X,m.Y,m.Z,values,m.Units);volume.Validate();return volume;
 }
}
