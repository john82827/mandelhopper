// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;using System.Collections.Concurrent;using System.IO.Compression;using System.Security.Cryptography;using System.Text;using System.Text.RegularExpressions;
namespace Mandelhopper.OfficialCore;
public sealed record CustomGpuFormula(int Id,string Code,string Hash){
 const int MaximumBytes=1048576;
 static readonly ConcurrentDictionary<int,CustomGpuFormula> sources=new();
 public static CustomGpuFormula Register(string code){
  if(code is null||Encoding.UTF8.GetByteCount(code)>MaximumBytes)throw new ArgumentException("Custom OpenCL source must be <=1 MiB.");code=code.Replace("\r\n","\n",StringComparison.Ordinal).Replace('\r','\n');if(!Regex.IsMatch(code,@"\bREAL4\s+CustomIteration\s*\(")||Regex.IsMatch(code,@"\b__kernel\b|\bkernel\s+void\b"))throw new ArgumentException("Custom source requires REAL4 CustomIteration(z,fractal,aux), not a separate kernel.");
  string hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));int id=1000000+(int)(Convert.ToUInt32(hash[..6],16)&0x7fffff);var candidate=new CustomGpuFormula(id,code,hash);var existing=sources.GetOrAdd(id,candidate);if(existing.Hash!=hash)throw new InvalidOperationException("Custom formula ID collision; no existing source was overwritten.");return existing;
 }
 public static bool TryGet(int id,out CustomGpuFormula value)=>sources.TryGetValue(id,out value!);
 public static string Decode(string encoded){
  byte[] input=Convert.FromBase64String(encoded);if(input.Length<6||input.Length>MaximumBytes)throw new ArgumentException("Invalid Qt-compressed custom formula.");uint expected=BinaryPrimitives.ReadUInt32BigEndian(input);if(expected>MaximumBytes)throw new ArgumentException("Custom source expansion exceeds1 MiB.");using var stream=new ZLibStream(new MemoryStream(input,4,input.Length-4),CompressionMode.Decompress);using var output=new MemoryStream();byte[] buffer=new byte[4096];int read;while((read=stream.Read(buffer))>0){if(output.Length+read>MaximumBytes)throw new ArgumentException("Custom source expansion exceeds1 MiB.");output.Write(buffer,0,read);}if(output.Length!=expected)throw new ArgumentException("Custom source length differs from its Qt compression header.");return new UTF8Encoding(false,true).GetString(output.ToArray());
 }
 public static string Encode(string code){byte[] input=Encoding.UTF8.GetBytes(code);if(input.Length>MaximumBytes)throw new ArgumentException("Custom source must be <=1 MiB.");using var output=new MemoryStream();byte[] header=new byte[4];BinaryPrimitives.WriteUInt32BigEndian(header,(uint)input.Length);output.Write(header);using(var stream=new ZLibStream(output,CompressionLevel.Optimal,true))stream.Write(input);return Convert.ToBase64String(output.ToArray());}
 internal string GpuCode(){
  string text=Code;var names=Regex.Matches(text,@"\b(?:REAL[234]?|float[234]?|int[234]?|uint[234]?|void|bool)\s+(\w+)\s*\(").Select(m=>m.Groups[1].Value).Distinct().ToArray();foreach(string name in names)text=Regex.Replace(text,@"\b"+Regex.Escape(name)+@"\b",name=="CustomIteration"?"mhoc_formula_"+Id:"mhoc_custom_"+Id+"_"+name);return text;
 }
}
