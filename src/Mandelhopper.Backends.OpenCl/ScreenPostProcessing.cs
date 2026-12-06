// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Text;
namespace Mandelhopper.Backends.OpenCl;
internal static class ScreenPostProcessingSource{
 static string Kernel(string source,string name){int start=source.IndexOf("__kernel void "+name+"(",StringComparison.Ordinal);if(start<0)throw new InvalidOperationException("Screen filter boundary missing: "+name);int end=source.IndexOf('{',start),depth=1;while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}if(depth!=0)throw new InvalidOperationException("Screen filter incomplete: "+name);return source[start..(end+1)];}
 internal static string Build(string render){string hdr=Kernel(render,"mh_hdr_blur"),chromatic=Kernel(render,"mh_chromatic");
  const string size="p[2]*(width+height)*.001f",radial="((float)y/height-.5f)*(float)height/width";if(!hdr.Contains(size,StringComparison.Ordinal)||!chromatic.Contains(radial,StringComparison.Ordinal))throw new InvalidOperationException("Global screen coordinate boundary drifted.");
  string windowHdr=hdr.Replace("mh_hdr_blur(","mh_window_hdr_blur(",StringComparison.Ordinal).Replace(size,"p[2]*(width+(int)p[5])*.001f",StringComparison.Ordinal);
  string windowChromatic=chromatic.Replace("mh_chromatic(","mh_window_chromatic(",StringComparison.Ordinal).Replace(radial,"((float)(y+(int)p[5])/(int)p[6]-.5f)*(float)(int)p[6]/width",StringComparison.Ordinal);
  string ssao=Kernel(render,"mh_ssao");
  if(!ssao.Contains("int q=(xx+yy*width)*11;",StringComparison.Ordinal))throw new InvalidOperationException("SSAO window addressing boundary drifted.");
  string windowSsao=ssao.Replace("mh_ssao(","mh_window_ssao(",StringComparison.Ordinal)
   .Replace("height=(int)p[1]","height=(int)p[10]",StringComparison.Ordinal)
   .Replace("y=i/width,k=i*11","y=i/width+(int)p[11],k=i*11",StringComparison.Ordinal)
   .Replace("seed=i;","seed=x+y*width;",StringComparison.Ordinal)
   .Replace("int q=(xx+yy*width)*11;float z2=input[q+4];","int localY=yy-(int)p[9];if(localY<0||localY>=(int)p[1])continue;float z2=input[(int)p[12]+xx+localY*width];",StringComparison.Ordinal);
  return Kernel(render,"mh_dof")+"\n"+hdr+"\n"+chromatic+"\n"+windowHdr+"\n"+windowChromatic+"\n"+windowSsao+"\n"+MonteCarloDenoiserShaderSource.Kernels;
 }
}
public sealed partial class OpenClMandelbulb{
 nint postProgram;readonly Dictionary<string,nint> postKernels=new(StringComparer.Ordinal);
 // Internal role used only after raw rendering has finished. No fractal program
 // or geometry kernels are compiled in this context.
 internal static OpenClMandelbulb CreatePostProcessor(GpuDevice device,Action<string>? progress=null)=>new(device,true,progress);
 private OpenClMandelbulb(GpuDevice device,bool postOnly,Action<string>? progress){if(!postOnly)throw new ArgumentException("Post-processing role required.");Device=device;AboxProgramLayout=-1;initializationProgress=progress;ConfigureDriverJitCache();try{context=Native.clCreateContext(0,1,[device.Handle],0,0,out var result);Check(result,"post-processing context");queue=Native.clCreateCommandQueue(context,device.Handle,0,out result);Check(result,"post-processing queue");}catch{Dispose();throw;}}
 private float[] ExecutePost(string name,float[] input,float[] parameters,int count,System.Threading.CancellationToken cancellation=default,int outputStride=0){
  cancellation.ThrowIfCancellationRequested();
  if(context==0&&pendingInitialization is not null){postOnlyEngine??=CreatePostProcessor(Device,initializationProgress);return postOnlyEngine.ExecutePost(name,input,parameters,count,cancellation,outputStride);}
  ObjectDisposedException.ThrowIf(context==0,this);if(count<1||count>16777216||(outputStride==0&&input.Length%count!=0))throw new ArgumentException("Invalid bounded screen filter dimensions.");
  int stride=outputStride>0?outputStride:input.Length/count;
  int outputLength=checked(count*stride);
  if(postProgram==0){string source=ScreenPostProcessingSource.Build(RenderSource),cache=OpenClProgramCache.PathFor(Device,Info(Device.Handle,0x102D),source);lock(ProgramBuildGates.GetOrAdd(cache,_=>new object())){
   postProgram=OpenClProgramCache.TryLoad(context,Device,cache,out _);bool cached=postProgram!=0;int failure=0;if(!cached){postProgram=Native.clCreateProgramWithSource(context,1,[source],null,out failure);Check(failure,"screen filter program");}
   initializationProgress?.Invoke("GPU screen filter initialization");failure=OpenClProgramCompiler.Run(Device.Vendor,()=>Native.clBuildProgram(postProgram,1,[Device.Handle],cached?null:"-cl-std=CL1.2",0,0));
   if(failure!=0&&cached){Native.clReleaseProgram(postProgram);postProgram=Native.clCreateProgramWithSource(context,1,[source],null,out failure);Check(failure,"screen filter cache fallback");cached=false;failure=OpenClProgramCompiler.Run(Device.Vendor,()=>Native.clBuildProgram(postProgram,1,[Device.Handle],"-cl-std=CL1.2",0,0));}
   if(failure!=0){Native.clGetProgramBuildInfo(postProgram,Device.Handle,0x1183,0,null,out var size);var log=new byte[(int)size];Native.clGetProgramBuildInfo(postProgram,Device.Handle,0x1183,size,log,out _);Native.clReleaseProgram(postProgram);postProgram=0;throw new InvalidOperationException("Screen filter OpenCL: "+Encoding.UTF8.GetString(log));}if(!cached)OpenClProgramCache.TrySave(postProgram,cache);
  }}
  if(!postKernels.TryGetValue(name,out var filter)){filter=Native.clCreateKernel(postProgram,name,out var result);Check(result,"screen filter kernel");postKernels.Add(name,filter);}
  nint a=0,p=0,o=0;try{a=Buffer(input);p=Buffer(parameters);o=Native.clCreateBuffer(context,2,checked((nuint)outputLength*4),0,out var result);Check(result,"screen filter output");Check(Native.clSetKernelArg(filter,0,(nuint)IntPtr.Size,ref a),"screen filter input");Check(Native.clSetKernelArg(filter,1,(nuint)IntPtr.Size,ref p),"screen filter parameters");Check(Native.clSetKernelArg(filter,2,(nuint)IntPtr.Size,ref o),"screen filter destination");var output=new float[outputLength];var pin=GCHandle.Alloc(output,GCHandleType.Pinned);try{for(int start=0;start<count;start+=4096){cancellation.ThrowIfCancellationRequested();int work=Math.Min(4096,count-start);Check(Native.clEnqueueNDRangeKernel(queue,filter,1,[(nuint)start],[(nuint)work],null,0,0,0),"screen filter dispatch");nuint offset=checked((nuint)start*(nuint)stride*4),bytes=checked((nuint)work*(nuint)stride*4);Check(Native.clEnqueueReadBuffer(queue,o,1,offset,bytes,pin.AddrOfPinnedObject()+checked((nint)offset),0,0,0),"screen filter read");}}finally{pin.Free();}return output;}finally{if(a!=0)Native.clReleaseMemObject(a);if(p!=0)Native.clReleaseMemObject(p);if(o!=0)Native.clReleaseMemObject(o);}
 }
 private void ReleasePostProcessing(){foreach(var kernel in postKernels.Values)if(kernel!=0)Native.clReleaseKernel(kernel);postKernels.Clear();if(postProgram!=0){Native.clReleaseProgram(postProgram);postProgram=0;}}
}

