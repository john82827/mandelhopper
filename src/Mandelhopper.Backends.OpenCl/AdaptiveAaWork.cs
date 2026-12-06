// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb
{
 internal static List<(int Offset,int Count)> ActiveRenderRuns(byte[] mask,int tile=16)
 {
  var runs=new List<(int,int)>();int start=-1;
  for(int at=0;at<mask.Length;at+=tile){int end=Math.Min(at+tile,mask.Length);bool active=false;for(int i=at;i<end;i++)active|=mask[i]!=0;
   if(active&&start<0)start=at;
   if(!active&&start>=0){runs.Add((start,at-start));start=-1;}
  }
  if(start>=0)runs.Add((start,mask.Length-start));return runs;
 }
 internal static bool[] AdaptiveAaActivePixels(IReadOnlyList<RenderFrame> samples,int total)
 {
  if(samples.Count<5||total<=5)throw new ArgumentException("Five completed AA samples and a larger final count required.");
  var first=samples[0];var active=new bool[checked(first.Width*first.Height)];
  for(int i=0;i<active.Length;i++){
   float range=0;
   for(int channel=0;channel<3;channel++){
    float low=1e30f,high=-1e30f;
    for(int k=0;k<5;k++){float v=samples[k].Pixels[i*8+channel];low=Math.Min(low,v);high=Math.Max(high,v);}
    range=Math.Max(range,high-low);
   }
   // This is precisely CombineAa's FINAL-count condition. Earlier progressive
   // combines have a looser threshold and also ignore every omitted sample.
   active[i]=!(range<1f/total);
  }
  return active;
 }
}
