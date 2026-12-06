// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Threading;
namespace Mandelhopper.Core;
public sealed record CaptureOutputResult(string PngPath,RenderDataPacket? Data);
public static class CaptureOutput {
 public static void ValidateDestination(string path,bool keepData){if(string.IsNullOrWhiteSpace(path)){if(keepData)return;throw new ArgumentException("Provide a PNG path, or enable RD for data-only Capture.");}if(!Path.IsPathFullyQualified(path)||!string.Equals(Path.GetExtension(path),".png",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Provide an absolute .png path, or clear Path for data-only Capture with RD enabled.");if(!Directory.Exists(OutputFolder.Prepare(Path.GetDirectoryName(path)!)))throw new ArgumentException("PNG output directory must exist; clear Path for data-only Capture with RD enabled.");}
 public static CaptureOutputResult Write(RenderFrame frame,RayCamera camera,string units,string path,bool keepData,CancellationToken cancellation=default){ValidateDestination(path,keepData);cancellation.ThrowIfCancellationRequested();var data=keepData?RenderDataPacket.Capture(frame,camera,units):null;if(string.IsNullOrWhiteSpace(path))return new("",data);string parent=Path.GetDirectoryName(path)!,stem=Path.GetFileNameWithoutExtension(path);for(int i=0;i<=10000;i++){cancellation.ThrowIfCancellationRequested();string candidate=i==0?path:Path.Combine(parent,stem+"-"+i+".png");try{PngWriter.Save(frame,candidate);return new(candidate,data);}catch(IOException e)when((e.HResult&0xffff)is 80 or 183){}}throw new IOException("Too many existing PNG files.");}
}
