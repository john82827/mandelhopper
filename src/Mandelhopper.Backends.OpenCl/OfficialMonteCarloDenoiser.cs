// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Threading;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 /// <summary>Official filter on display radiance. Raw film, alpha and geometry channels remain intact.</summary>
 public RenderFrame DenoiseMonteCarloFrame(RenderFrame frame,float[]noise,bool[]capped,int strength,bool preserveGeometry,int loop,CancellationToken token=default,float[]?filterDepth=null,float[]?filterNormals=null){
  new MonteCarloDenoiseControls(true,strength,preserveGeometry).Validate();int count=checked(frame.Width*frame.Height);if(count<1||count>16777216||frame.Pixels.Length!=count*8||noise.Length!=count||capped.Length!=count||filterDepth is not null&&filterDepth.Length!=count)throw new ArgumentException("MC denoiser dimensions differ.");if(loop<3)return frame;var normals=filterNormals??frame.SurfaceNormals;if(preserveGeometry&&(normals is null||normals.Length!=count*3))throw new ArgumentException("MC geometry-preserving denoiser needs world normals.");token.ThrowIfCancellationRequested();var input=new float[count*12];for(int i=0;i<count;i++){int k=i*12;Array.Copy(frame.Pixels,i*8,input,k,3);float z=filterDepth?[i]??frame.Pixels[i*8+4];input[k+3]=z>0?z:1e20f;if(normals is not null)Array.Copy(normals,i*3,input,k+4,3);if(!float.IsFinite(noise[i])||noise[i]<0)throw new ArgumentException("MC denoiser noise must be finite and nonnegative.");input[k+7]=noise[i];input[k+8]=capped[i]?1:0;}var engine=this;var config=new float[]{frame.Width,frame.Height,strength,preserveGeometry?1:0,loop};var lens=engine.ExecutePost("mh_mc_denoise_lens",input,config,count,token);token.ThrowIfCancellationRequested();var median=engine.ExecutePost("mh_mc_denoise_median",lens,config,count,token);token.ThrowIfCancellationRequested();var output=(float[])frame.Pixels.Clone();for(int i=0;i<count;i++)Array.Copy(median,i*12,output,i*8,3);return frame with{Pixels=output};
 }
}


