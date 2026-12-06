// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.IO;using System.IO.Compression;using System.Buffers.Binary;using System.Text;using System.Threading;
namespace Mandelhopper.Core;

/// <summary>One PNG/zlib stream, bounded scanline and IDAT buffers. Never holds the whole image.</summary>
public static class PngStripWriter {
 static readonly uint[] Table=MakeTable();
 static uint[] MakeTable(){var t=new uint[256];for(uint i=0;i<256;i++){uint v=i;for(int j=0;j<8;j++)v=(v&1)!=0?0xedb88320u^(v>>1):v>>1;t[i]=v;}return t;}
 static void Chunk(Stream s,string type,ReadOnlySpan<byte> data){Span<byte> n=stackalloc byte[4];BinaryPrimitives.WriteInt32BigEndian(n,data.Length);s.Write(n);byte[] tag=Encoding.ASCII.GetBytes(type);s.Write(tag);s.Write(data);uint crc=uint.MaxValue;foreach(byte b in tag)crc=Table[(crc^b)&255]^(crc>>8);foreach(byte b in data)crc=Table[(crc^b)&255]^(crc>>8);BinaryPrimitives.WriteUInt32BigEndian(n,~crc);s.Write(n);}
 sealed class IdatStream(Stream destination):Stream {
  readonly byte[] buffer=new byte[65536];int count;
  public override void Write(byte[] b,int offset,int length)=>Write(b.AsSpan(offset,length));
  public override void Write(ReadOnlySpan<byte> b){while(!b.IsEmpty){int n=Math.Min(buffer.Length-count,b.Length);b[..n].CopyTo(buffer.AsSpan(count));count+=n;b=b[n..];if(count==buffer.Length)Flush();}}
  public override void Flush(){if(count>0){Chunk(destination,"IDAT",buffer.AsSpan(0,count));count=0;}}
  public override bool CanRead=>false;public override bool CanSeek=>false;public override bool CanWrite=>true;public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();public override long Seek(long o,SeekOrigin p)=>throw new NotSupportedException();public override void SetLength(long n)=>throw new NotSupportedException();
 }
 public static void Save(string path,int width,int height,int rows,Func<int,int,RenderFrame> render,CancellationToken token=default,Action<int>? progress=null){
  if(!Path.IsPathFullyQualified(path)||width<1||height<1||width>32768||height>32768||rows<1||rows>128||(long)width*rows>262144)throw new ArgumentException("Valid absolute PNG path, dimensions1..32768 and bounded1..128 strip rows required.");
  token.ThrowIfCancellationRequested();using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
  file.Write(new byte[]{137,80,78,71,13,10,26,10});var ihdr=new byte[13];BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0,4),width);BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4,4),height);ihdr[8]=8;ihdr[9]=6;Chunk(file,"IHDR",ihdr);
  var idat=new IdatStream(file);var line=new byte[checked(width*4+1)];
  using(var z=new ZLibStream(idat,CompressionLevel.Fastest,true))for(int row=0;row<height;row+=rows){
   token.ThrowIfCancellationRequested();int count=Math.Min(rows,height-row);var frame=render(row,count);
   if(frame.Width!=width||frame.Height!=count||frame.Pixels.Length!=checked(width*count*8))throw new ArgumentException("Strip callback returned the wrong dimensions.");
   for(int y=0;y<count;y++){token.ThrowIfCancellationRequested();for(int x=0;x<width;x++)for(int c=0;c<4;c++){float v=frame.Pixels[(y*width+x)*8+c];if(!float.IsFinite(v))throw new InvalidDataException("Nonfinite PNG channel.");line[1+x*4+c]=(byte)Math.Clamp((int)Math.Round(Math.Clamp(v,0,1)*255f),0,255);}z.Write(line);}
   progress?.Invoke(row+count);
  }
  token.ThrowIfCancellationRequested();idat.Flush();Chunk(file,"IEND",ReadOnlySpan<byte>.Empty);file.Flush(true);
 }
}
