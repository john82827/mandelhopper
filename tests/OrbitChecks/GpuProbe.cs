// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using System.Text;
internal sealed class GpuProbe : IDisposable
{
    IntPtr context,queue;public IntPtr Device {get;}
    readonly bool cachePrograms;
    readonly Dictionary<string,IntPtr> programs=new();
    static void Check(int code){if(code!=0)throw new Exception("OpenCL error "+code);}
    public static IntPtr[] Devices(){Check(Native.clGetPlatformIDs(0,null,out var count));var platforms=new IntPtr[count];Check(Native.clGetPlatformIDs(count,platforms,out _));var result=new List<IntPtr>();foreach(var p in platforms){int e=Native.clGetDeviceIDs(p,4,0,null,out var n);if(e==-1)continue;Check(e);var ds=new IntPtr[n];Check(Native.clGetDeviceIDs(p,4,n,ds,out _));result.AddRange(ds);}return result.ToArray();}
    public GpuProbe(IntPtr device,bool cachePrograms=false){Device=device;this.cachePrograms=cachePrograms;context=Native.clCreateContext(IntPtr.Zero,1,[device],IntPtr.Zero,IntPtr.Zero,out var e);Check(e);queue=Native.clCreateCommandQueue(context,device,0,out e);Check(e);}
    public float[] Run(string source,string kernelName,float[] points,float[] constants,bool packedConstants=false,int? workItems=null,int? outputLength=null)
    {
        if(points.Length%4!=0||(!packedConstants&&points.Length!=constants.Length))throw new ArgumentException();
        IntPtr program=IntPtr.Zero,kernel=IntPtr.Zero,a=IntPtr.Zero,c=IntPtr.Zero,o=IntPtr.Zero;
        try{
            int e=0;
            if(!cachePrograms||!programs.TryGetValue(source,out program)){
            program=Native.clCreateProgramWithSource(context,1,[source],null,out e);Check(e);
            e=Native.clBuildProgram(program,1,[Device],"-cl-std=CL1.2",IntPtr.Zero,IntPtr.Zero);
            if(e!=0){Native.clGetProgramBuildInfo(program,Device,0x1183,0,null,out var size);var log=new byte[(int)size];Native.clGetProgramBuildInfo(program,Device,0x1183,size,log,out _);throw new Exception(Encoding.UTF8.GetString(log));}
            if(cachePrograms)programs.Add(source,program);
            }
            kernel=Native.clCreateKernel(program,kernelName,out e);Check(e);a=Buffer(points);c=Buffer(constants);
            float[] output=new float[outputLength??points.Length*2];o=Native.clCreateBuffer(context,2,(nuint)(output.Length*4),IntPtr.Zero,out e);Check(e);
            Check(Native.clSetKernelArg(kernel,0,(nuint)IntPtr.Size,ref a));Check(Native.clSetKernelArg(kernel,1,(nuint)IntPtr.Size,ref c));Check(Native.clSetKernelArg(kernel,2,(nuint)IntPtr.Size,ref o));
            Check(Native.clEnqueueNDRangeKernel(queue,kernel,1,null,[(nuint)(workItems??points.Length/4)],null,0,IntPtr.Zero,IntPtr.Zero));
            var pin=GCHandle.Alloc(output,GCHandleType.Pinned);try{Check(Native.clEnqueueReadBuffer(queue,o,1,0,(nuint)(output.Length*4),pin.AddrOfPinnedObject(),0,IntPtr.Zero,IntPtr.Zero));}finally{pin.Free();}return output;
        }finally{if(a!=IntPtr.Zero)Native.clReleaseMemObject(a);if(c!=IntPtr.Zero)Native.clReleaseMemObject(c);if(o!=IntPtr.Zero)Native.clReleaseMemObject(o);if(kernel!=IntPtr.Zero)Native.clReleaseKernel(kernel);if(program!=IntPtr.Zero&&(!cachePrograms||!programs.ContainsKey(source)))Native.clReleaseProgram(program);}
    }
    IntPtr Buffer(float[] x){var pin=GCHandle.Alloc(x,GCHandleType.Pinned);try{var p=Native.clCreateBuffer(context,4|32,(nuint)(x.Length*4),pin.AddrOfPinnedObject(),out var e);Check(e);return p;}finally{pin.Free();}}
    public void Dispose(){foreach(var program in programs.Values)Native.clReleaseProgram(program);programs.Clear();if(queue!=IntPtr.Zero)Native.clReleaseCommandQueue(queue);if(context!=IntPtr.Zero)Native.clReleaseContext(context);queue=context=IntPtr.Zero;}
    private static class Native

    {
        private const string Dll = "OpenCL.dll";
        [DllImport(Dll)] internal static extern int clGetPlatformIDs(uint count, [Out] IntPtr[]? platforms, out uint size);
        [DllImport(Dll)] internal static extern int clGetDeviceIDs(IntPtr platform, ulong type, uint count, [Out] IntPtr[]? devices, out uint size);
        [DllImport(Dll)] internal static extern int clGetDeviceInfo(IntPtr device, uint key, nuint size, [Out] byte[]? value, out nuint actual);
        [DllImport(Dll)] internal static extern IntPtr clCreateContext(IntPtr props, uint count, IntPtr[] devices, IntPtr callback, IntPtr user, out int error);
        [DllImport(Dll)] internal static extern IntPtr clCreateCommandQueue(IntPtr context, IntPtr device, ulong props, out int error);
        [DllImport(Dll, CharSet = CharSet.Ansi)] internal static extern IntPtr clCreateProgramWithSource(IntPtr context, uint count, string[] strings, nuint[]? lengths, out int error);
        [DllImport(Dll, CharSet = CharSet.Ansi)] internal static extern int clBuildProgram(IntPtr program, uint count, IntPtr[] devices, string options, IntPtr callback, IntPtr user);
        [DllImport(Dll)] internal static extern int clGetProgramBuildInfo(IntPtr program, IntPtr device, uint key, nuint size, [Out] byte[]? bytes, out nuint actual);
        [DllImport(Dll, CharSet = CharSet.Ansi)] internal static extern IntPtr clCreateKernel(IntPtr program, string name, out int error);
        [DllImport(Dll)] internal static extern IntPtr clCreateBuffer(IntPtr context, ulong flags, nuint bytes, IntPtr data, out int error);
        [DllImport(Dll)] internal static extern int clSetKernelArg(IntPtr kernel, uint index, nuint size, ref IntPtr value);
        [DllImport(Dll)] internal static extern int clEnqueueNDRangeKernel(IntPtr queue, IntPtr kernel, uint dimension, nuint[]? offset, nuint[] global, nuint[]? local, uint events, IntPtr wait, IntPtr result);
        [DllImport(Dll)] internal static extern int clEnqueueReadBuffer(IntPtr queue, IntPtr buffer, uint blocking, nuint offset, nuint size, IntPtr ptr, uint events, IntPtr wait, IntPtr result);
        [DllImport(Dll)] internal static extern int clReleaseMemObject(IntPtr memory);
        [DllImport(Dll)] internal static extern int clReleaseKernel(IntPtr kernel);
        [DllImport(Dll)] internal static extern int clReleaseProgram(IntPtr program);
        [DllImport(Dll)] internal static extern int clReleaseCommandQueue(IntPtr queue);
        [DllImport(Dll)] internal static extern int clReleaseContext(IntPtr context);
    }
}
