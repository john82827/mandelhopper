// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
namespace Mandelhopper.OfficialCore;

public sealed record OfficialParameterValue(string Key,double X=0,double Y=0,double Z=0,double W=0);
public sealed record OfficialFormulaMetadata(int Id,int DeType,int DeFunction,int AnalyticFunction,int Coloring,int ConstantPolicy,double Bailout);
/// <summary>One official parameter container and its unchanged upstream sFractal
/// preprocessing. No formula-specific C# conversion code exists in this layer.</summary>
public sealed class OfficialCoreContext:IDisposable
{
 [StructLayout(LayoutKind.Sequential)]struct Parameter{
  [MarshalAs(UnmanagedType.LPUTF8Str)]public string Key;
  public double X,Y,Z,W;
 }
 sealed class Handle:SafeHandleZeroOrMinusOneIsInvalid{
  public Handle():base(true){}
  public Handle(nint value):base(true){SetHandle(value);}
  protected override bool ReleaseHandle(){Native.mh_core_destroy(handle);return true;}
 }
 static class Native{
  const string Library="Mandelhopper.OfficialCore.Native.dll";
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern int mh_core_abi();
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern nint mh_core_contract();
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern nint mh_core_create([In]Parameter[] parameters,int count,StringBuilder error,int capacity);
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern void mh_core_destroy(nint handle);
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern int mh_core_parameter_size();
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern int mh_core_pack(Handle handle,[Out]byte[] output,int capacity,StringBuilder error,int errorCapacity);
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern int mh_core_metadata(int id,[Out]double[] output,StringBuilder error,int capacity);
  [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]internal static extern int mh_core_step(Handle handle,int id,[In,Out]double[] z,int count,[In,Out]double[] state,int stateCount,StringBuilder error,int capacity);
 }
 readonly Handle handle;
 static readonly Lazy<bool> verified=new(()=>{
  if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("This native core build targets Windows x64.");
  if(Native.mh_core_abi()!=1)throw new InvalidOperationException("Official core ABI mismatch.");
  string? contract;
  try{contract=Marshal.PtrToStringUTF8(Native.mh_core_contract());}catch(EntryPointNotFoundException e){throw new InvalidOperationException("Official core DLL predates the source contract; install matching managed/native files.",e);}
  if(contract!=OfficialGpuSources.Contract)throw new InvalidOperationException("Official core source contract mismatch; install matching managed/native files.");
  return true;
 });
 public static void VerifyRuntime()=>_=verified.Value;
 public OfficialCoreContext(IEnumerable<OfficialParameterValue> values){
  VerifyRuntime();
  var input=values.ToArray();if(input.Length is <1 or >8192||input.Select(p=>p.Key).Distinct(StringComparer.Ordinal).Count()!=input.Length||input.Any(p=>string.IsNullOrEmpty(p.Key)||p.Key.Contains('\0')||!double.IsFinite(p.X)||!double.IsFinite(p.Y)||!double.IsFinite(p.Z)||!double.IsFinite(p.W)))throw new ArgumentException("Unique named finite official parameters required.");
  var parameters=input.Select(p=>new Parameter{Key=p.Key,X=p.X,Y=p.Y,Z=p.Z,W=p.W}).ToArray();var error=new StringBuilder(4096);
  nint result=Native.mh_core_create(parameters,parameters.Length,error,error.Capacity);if(result==0)throw new InvalidOperationException(error.ToString());handle=new(result);
 }
 public byte[] PackOpenClParameters(){var bytes=new byte[Native.mh_core_parameter_size()];var error=new StringBuilder(4096);if(Native.mh_core_pack(handle,bytes,bytes.Length,error,error.Capacity)!=bytes.Length)throw new InvalidOperationException(error.ToString());return bytes;}
 public static OfficialFormulaMetadata Metadata(int id){VerifyRuntime();var output=new double[7];var error=new StringBuilder(4096);if(Native.mh_core_metadata(id,output,error,error.Capacity)!=1)throw new ArgumentException(error.ToString());return new((int)output[0],(int)output[1],(int)output[2],(int)output[3],(int)output[4],(int)output[5],output[6]);}
 public void Step(int formulaId,double[] vector,double[] sharedState){if(vector.Length!=4||sharedState.Length!=24)throw new ArgumentException("Vector[4] and full shared state[24] required.");var error=new StringBuilder(4096);if(Native.mh_core_step(handle,formulaId,vector,vector.Length,sharedState,sharedState.Length,error,error.Capacity)!=1)throw new InvalidOperationException(error.ToString());}
 public void Dispose()=>handle.Dispose();
}
