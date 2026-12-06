// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Legacy normalizedScreenPoint.y reversal, expressed as a per-eye
/// raster permutation. The camera's world basis and relative lights stay intact.</summary>
public static class RenderFrameOrientation
{
 public static RenderFrame FlipVertical(RenderFrame frame)
 {
  int pixels=checked(frame.Width*frame.Height);
  T[] Flip<T>(T[] source,int stride){if(source.Length!=checked(pixels*stride))throw new ArgumentException("Orientation buffer dimensions differ.");var result=new T[source.Length];int row=checked(frame.Width*stride);for(int y=0;y<frame.Height;y++)Array.Copy(source,y*row,result,(frame.Height-y-1)*row,row);return result;}
  return frame with{Pixels=Flip(frame.Pixels,8),SurfaceNormals=frame.SurfaceNormals is{} n?Flip(n,3):null,TransmissionDiagnostics=frame.TransmissionDiagnostics is{} t?t with{Throughput=Flip(t.Throughput,4)}:null,SamplingDiagnostics=frame.SamplingDiagnostics is{} s?s with{NoisePercent=Flip(s.NoisePercent,1),Converged=Flip(s.Converged,1),PathRisk=Flip(s.PathRisk,1)}:null};
 }
}
