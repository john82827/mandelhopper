// SPDX-License-Identifier: GPL-3.0-or-later
// Adapted from Mandelbulber2.34 cDenoiser (Copyright2021-23 Mandelbulber Team;
// author Krzysztof Marczak), GPL-3.0-or-later: noise radius, circular weights,
// depth/normal weights and median mixing. Keep raw geometry and capped rays intact.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public static class TransmissionDenoiser {
 public static RenderFrame Apply(RenderFrame frame,float[] noise,bool[] capped,int strength,bool preserveGeometry,int samples,CancellationToken cancellation=default){
  if(strength<1||strength>4)throw new ArgumentOutOfRangeException(nameof(strength));int width=frame.Width,height=frame.Height,n=width*height;if(noise.Length!=n||capped.Length!=n)throw new ArgumentException("Diagnostic dimensions differ");
  float maxRadius=new float[]{5,10,15,30}[strength-1],minRadius=new float[]{.4f,.6f,.7f,1}[strength-1],maxMedian=new float[]{1.1f,2,4,6}[strength-1],noiseMultiplier=new float[]{2500,5000,15000,30000}[strength-1],depthFactor=strength<3?100:strength==3?10:7,normalFactor=strength<3?10:3;
  var radius=new float[n];for(int i=0;i<n;i++)radius[i]=Math.Min(MathF.Sqrt(Math.Max(0,noise[i])*noiseMultiplier)+minRadius,maxRadius);
  var source=frame.Pixels;var blurred=(float[])source.Clone();var options=new ParallelOptions{CancellationToken=cancellation};
  float GeometryWeight(int i,int j){
   if(capped[j]||(source[i*8+4]>=0)!=(source[j*8+4]>=0))return 0;if(!preserveGeometry)return 1;
   float z=source[i*8+4],z2=source[j*8+4];if(z<0)return 1;
   if(frame.SurfaceNormals is not {} normals)return i==j?1:0;float square=0;for(int c=0;c<3;c++){float d=normals[i*3+c]-normals[j*3+c];square+=d*d;}float w=Math.Clamp(1-MathF.Sqrt(square)*normalFactor,0,1),delta=Math.Abs((z-z2)/Math.Max(z,1e-10f));if(delta>=1/depthFactor)return 0;return w*(delta>0?Math.Clamp(1/(delta*depthFactor),0,1):1);
  }
  Parallel.For(0,height,options,y=>{for(int x=0;x<width;x++){int i=y*width+x;if(capped[i])continue;float r=radius[i],total=0,rr=0,gg=0,bb=0;int extent=(int)(r+1);for(int dy=-extent;dy<=extent;dy++)for(int dx=-extent;dx<=extent;dx++){int xx=x+dx,yy=y+dy;if(xx<0||yy<0||xx>=width||yy>=height)continue;int j=yy*width+xx;float w=Math.Clamp(r-MathF.Sqrt(dx*dx+dy*dy),0,1);if(w<.001f)continue;float nw=GeometryWeight(i,j)*Math.Clamp(radius[j]/r,0,1);if(r<=maxMedian)nw*=.2f;if(i==j)nw=1;w*=nw;if(w<=0)continue;rr+=source[j*8]*w;gg+=source[j*8+1]*w;bb+=source[j*8+2]*w;total+=w;}if(total>0){blurred[i*8]=rr/total;blurred[i*8+1]=gg/total;blurred[i*8+2]=bb/total;}}});
  var output=(float[])blurred.Clone();Parallel.For(0,height,options,y=>{var red=new float[225];var green=new float[225];var blue=new float[225];for(int x=0;x<width;x++){int i=y*width+x;if(capped[i]||radius[i]>maxMedian)continue;float r=radius[i],weight=1;if(r<1+minRadius){weight=Math.Max(0,r-minRadius);r=1;}int extent=(int)(r+1),count=0;for(int dy=-extent;dy<=extent;dy++)for(int dx=-extent;dx<=extent;dx++){int xx=x+dx,yy=y+dy;if(xx<0||yy<0||xx>=width||yy>=height||dx*dx+dy*dy>r*r)continue;int j=yy*width+xx;if(GeometryWeight(i,j)<=.5f)continue;float z=source[i*8+4],z2=source[j*8+4];if(preserveGeometry&&z>1e-10f&&Math.Abs((z-z2)/z)>=1/depthFactor)continue;red[count]=blurred[j*8];green[count]=blurred[j*8+1];blue[count]=blurred[j*8+2];count++;}if(count>2){Array.Sort(red,0,count);Array.Sort(green,0,count);Array.Sort(blue,0,count);float mix=weight/(samples/50f+1);output[i*8]=blurred[i*8]*(1-mix)+red[count/2]*mix;output[i*8+1]=blurred[i*8+1]*(1-mix)+green[count/2]*mix;output[i*8+2]=blurred[i*8+2]*(1-mix)+blue[count/2]*mix;}}});
  return frame with{Pixels=output};
 }
}
