// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Threading;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
/// <summary>Owned disk scratch; full-image film never needs a full-image allocation.</summary>
internal sealed class TiledSamplingSpool:IDisposable{
 const int Words=18;
 sealed record Tile(string Path,int Row,int Rows,int Samples,bool Normals,bool DepthMean,bool NormalMean,bool AoSurface=false);
 readonly List<Tile> tiles=new();readonly string folder;readonly int width,height;readonly bool sampling;int nextRow;
 internal int MaximumSamples{get;private set;}
 internal TiledSamplingSpool(string parent,int width,int height):this(parent,width,height,true){}
 internal TiledSamplingSpool(string parent,int width,int height,bool sampling){if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(parent))throw new ArgumentException("Existing absolute sampling scratch parent required.");TiledCapture.RegionRows(width,height,1);this.width=width;this.height=height;this.sampling=sampling;folder=Path.Combine(parent,".mandelhopper-sampling-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);}
 internal void Append(int row,RenderFrame frame,CancellationToken token){
  if(!sampling){
   if(row!=nextRow||frame.Width!=width||frame.Height<1||row>height-frame.Height||(long)width*frame.Height>TiledCapture.MaximumStripPixels||frame.Pixels.Length!=width*frame.Height*8)throw new ArgumentException("Invalid image processing strip.");
   token.ThrowIfCancellationRequested();
   int pixels=width*frame.Height;var surface=frame.ScreenSpaceSurface;
   if(surface is not null&&surface.Length!=pixels*3||tiles.Count>0&&tiles[0].AoSurface!=(surface is not null))throw new ArgumentException("Image film AO channel layout differs.");
   float[] words=frame.Pixels;
   if(surface is not null){words=new float[pixels*11];for(int i=0;i<pixels;i++){Array.Copy(frame.Pixels,i*8,words,i*11,8);Array.Copy(surface,i*3,words,i*11+8,3);}}
   string imagePath=Path.Combine(folder,row.ToString("D6")+".film");tiles.Add(new(imagePath,row,frame.Height,1,false,false,false,surface is not null));
   using(var stream=new FileStream(imagePath,FileMode.CreateNew,FileAccess.Write,FileShare.None))stream.Write(MemoryMarshal.AsBytes(words.AsSpan()));
   nextRow+=frame.Height;MaximumSamples=1;return;
  }
  if(row!=nextRow||frame.Width!=width||frame.Height<1||row>height-frame.Height||(long)width*frame.Height>TiledCapture.MaximumStripPixels||frame.Pixels.Length!=width*frame.Height*8||frame.SamplingFilm is not{} film||frame.SamplingStatistics is not{} stats)throw new ArgumentException("Invalid raw sampling strip.");
  int count=width*frame.Height;if(film.Variance.Length!=count||film.Capped.Length!=count||film.FilterVariance.Length!=0&&film.FilterVariance.Length!=count||frame.SurfaceNormals is{} normals&&normals.Length!=count*3||film.InverseDepth is{} depth&&depth.Length!=count||film.NormalMean is{} mean&&mean.Length!=count*3)throw new ArgumentException("Sampling scratch channels differ.");
  token.ThrowIfCancellationRequested();var data=new float[count*Words];for(int i=0;i<count;i++){int k=i*Words;Array.Copy(frame.Pixels,i*8,data,k,8);if(frame.SurfaceNormals is{} n)Array.Copy(n,i*3,data,k+8,3);data[k+11]=film.Variance[i];if(film.FilterVariance.Length>0)data[k+12]=film.FilterVariance[i];if(film.InverseDepth is{} d)data[k+13]=d[i];if(film.NormalMean is{} m)Array.Copy(m,i*3,data,k+14,3);data[k+17]=film.Capped[i]?1:0;}
  string path=Path.Combine(folder,row.ToString("D6")+".film");var tile=new Tile(path,row,frame.Height,stats.Samples,frame.SurfaceNormals is not null,film.InverseDepth is not null,film.NormalMean is not null);tiles.Add(tile);
  using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(MemoryMarshal.AsBytes(data.AsSpan()));stream.Flush();}nextRow+=frame.Height;MaximumSamples=Math.Max(MaximumSamples,stats.Samples);
 }
 internal RenderFrame Read(int row,int rows,bool primary,CancellationToken token){
  if(nextRow!=height||row<0||rows<1||row>height-rows||(long)width*rows>16777216)throw new ArgumentException("Incomplete or oversized sampling scratch window.");
  if(!sampling){
   var data=new float[checked(width*rows*8)];float[]? surface=tiles[0].AoSurface?new float[width*rows*3]:null;
   int stride=surface is null?8:11,copiedRows=0;
   foreach(var tile in tiles.Where(t=>t.Row<row+rows&&t.Row+t.Rows>row)){
    token.ThrowIfCancellationRequested();int start=Math.Max(row,tile.Row),end=Math.Min(row+rows,tile.Row+tile.Rows),n=(end-start)*width,offset=(start-row)*width;
    using var stream=File.OpenRead(tile.Path);if(stream.Length!=(long)width*tile.Rows*stride*4)throw new InvalidDataException("Image scratch length changed.");
    stream.Position=(long)(start-tile.Row)*width*stride*4;
    if(surface is null)stream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan(offset*8,n*8)));
    else{var words=new float[n*stride];stream.ReadExactly(MemoryMarshal.AsBytes(words.AsSpan()));for(int i=0;i<n;i++){Array.Copy(words,i*11,data,(offset+i)*8,8);Array.Copy(words,i*11+8,surface,(offset+i)*3,3);}}
    copiedRows+=end-start;
   }
   if(copiedRows!=rows)throw new InvalidDataException("Image scratch window missing rows.");
   return new(width,rows,data){ScreenSpaceSurface=surface};
  }
  int count=checked(width*rows);var pixels=new float[count*8];var normals=new float[count*3];var variance=new float[count];var filter=new float[count];var depth=new float[count];var normalMean=new float[count*3];var capped=new bool[count];bool hasNormals=false,hasDepth=false,hasMean=false;int copied=0;
  foreach(var tile in tiles.Where(t=>t.Row<row+rows&&t.Row+t.Rows>row)){
   token.ThrowIfCancellationRequested();var data=new float[width*tile.Rows*Words];using(var stream=File.OpenRead(tile.Path)){if(stream.Length!=data.LongLength*4)throw new InvalidDataException("Sampling scratch length changed.");stream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));}
   int begin=Math.Max(tile.Row,row),end=Math.Min(tile.Row+tile.Rows,row+rows);hasNormals|=tile.Normals;hasDepth|=tile.DepthMean;hasMean|=tile.NormalMean;
   for(int y=begin;y<end;y++)for(int x=0;x<width;x++){int from=((y-tile.Row)*width+x)*Words,i=(y-row)*width+x;Array.Copy(data,from,pixels,i*8,8);Array.Copy(data,from+8,normals,i*3,3);variance[i]=data[from+11];filter[i]=primary&&tile.Samples<MaximumSamples?0:data[from+12];depth[i]=data[from+13];Array.Copy(data,from+14,normalMean,i*3,3);capped[i]=data[from+17]!=0;copied++;}
  }
  if(copied!=count)throw new InvalidDataException("Sampling scratch window is missing pixels.");return new(width,rows,pixels){SurfaceNormals=hasNormals?normals:null,SamplingFilm=new(variance,filter,capped,hasDepth?depth:null,hasMean?normalMean:null),SamplingStatistics=new(MaximumSamples,MaximumSamples,0,0,count,false,capped.Count(v=>v),0)};
 }
 internal TiledSamplingSpool FilterScreenSpaceAo(string parent,OpenClMandelbulb post,RayCamera camera,AmbientOcclusionControls ao,int stripRows,CancellationToken token,Action<int>? progress){
  var filtered=new TiledSamplingSpool(parent,width,height,false);
  try{
   // Cache just the depth plane when it fits the same bounded AO budget.
   // Larger films continue to stream bounded neighborhoods from the spool.
   Action<float[],int,int,int>? copyDepth=null;
   if((long)width*height<=OpenClMandelbulb.MaximumScreenSpaceDepthPixels){
    var depth=new float[width*height];
    for(int row=0;row<height;row+=stripRows){
     var frame=Read(row,Math.Min(stripRows,height-row),false,token);
     for(int i=0;i<frame.Width*frame.Height;i++)depth[row*width+i]=frame.Pixels[i*8+4];
    }
    copyDepth=(buffer,offset,row,rows)=>Array.Copy(depth,row*width,buffer,offset,rows*width);
   }
   for(int row=0;row<height;row+=stripRows){
    token.ThrowIfCancellationRequested();int count=Math.Min(stripRows,height-row);
    var frame=post.ScreenSpaceAoRegion(camera,ao,width,height,row,count,(start,rows)=>Read(start,rows,false,token),token,copyDepth);
    filtered.Append(row,frame,token);progress?.Invoke(row+count);
   }
   return filtered;
  }catch{filtered.Dispose();throw;}
 }
 public void Dispose(){foreach(var tile in tiles)try{File.Delete(tile.Path);}catch(IOException){}catch(UnauthorizedAccessException){}try{Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}}
}

