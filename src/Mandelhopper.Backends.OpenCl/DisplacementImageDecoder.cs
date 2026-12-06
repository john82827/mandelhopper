// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.IO;using System.IO.Compression;using System.Collections.Generic;
namespace Mandelhopper.Backends.OpenCl;
internal static class DisplacementImageDecoder{
 // Official texture.cpp loads RGB8/256 or RGB16/65536. opencl_textures_data.cpp
 // then stores floor(red*65535) in the displacement texture's two gray bytes.
 internal static float[] Decode(string path,ImageAsset image){
  var high=Read16BitPng(path,image.Width,image.Height);if(high is not null)return high;
  var result=new float[image.Width*image.Height];for(int i=0;i<result.Length;i++)result[i]=(int)(image.Rgb[i*3]/256d*65535);return result;
 }
 internal static float[]? Read16BitPng(string path,int width,int height){
  if(string.IsNullOrWhiteSpace(path))return null;using var file=File.OpenRead(path);Span<byte> signature=stackalloc byte[8];if(file.Read(signature)!=8||!signature.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))return null;
  using var reader=new BinaryReader(file);using var compressed=new MemoryStream();int channels=0,bits=0;bool header=false;
  uint U32(){Span<byte>b=stackalloc byte[4];file.ReadExactly(b);return System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(b);}
  while(file.Position<file.Length){uint length=U32();if(length>int.MaxValue||length>file.Length-file.Position-8)throw new InvalidDataException("Invalid displacement PNG chunk.");string type=System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));var data=reader.ReadBytes((int)length);U32();
   if(type=="IHDR"){if(data.Length!=13)throw new InvalidDataException("Invalid PNG header.");bits=data[8];if(bits!=16)return null;if(System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(0,4))!=width||System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(4,4))!=height)throw new InvalidDataException("Displacement image dimensions changed.");channels=data[9] switch{0=>1,2=>3,4=>2,6=>4,_=>throw new NotSupportedException("16-bit displacement PNG color type is unsupported.")};if(data[10]!=0||data[11]!=0||data[12]!=0)throw new NotSupportedException("16-bit displacement PNG requires standard non-interlaced scanlines.");header=true;}
   else if(type=="IDAT")compressed.Write(data);else if(type=="IEND")break;
  }
  if(!header||bits!=16)throw new InvalidDataException("Displacement PNG has no header.");compressed.Position=0;using var zlib=new ZLibStream(compressed,CompressionMode.Decompress);int bpp=channels*2,stride=checked(width*bpp);var previous=new byte[stride];var line=new byte[stride];var values=new float[checked(width*height)];
  int Paeth(int a,int b,int c){int p=a+b-c,pa=Math.Abs(p-a),pb=Math.Abs(p-b),pc=Math.Abs(p-c);return pa<=pb&&pa<=pc?a:pb<=pc?b:c;}
  for(int y=0;y<height;y++){int filter=zlib.ReadByte();if(filter<0||filter>4)throw new InvalidDataException("Invalid displacement PNG scanline.");zlib.ReadExactly(line);for(int x=0;x<stride;x++){int left=x>=bpp?line[x-bpp]:0,above=previous[x],upperLeft=x>=bpp?previous[x-bpp]:0;int add=filter switch{0=>0,1=>left,2=>above,3=>(left+above)/2,_=>Paeth(left,above,upperLeft)};line[x]=unchecked((byte)(line[x]+add));}for(int x=0;x<width;x++){int red=(line[x*bpp]<<8)+line[x*bpp+1];values[y*width+x]=red==0?0:red-1;}(line,previous)=(previous,line);}
  if(zlib.ReadByte()!=-1)throw new InvalidDataException("Extra displacement PNG scanline data.");return values;
 }
}
