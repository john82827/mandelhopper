// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
// One generic operation for every registered upstream formula/Transform.
// ParameterBlock is produced by the official sFractal + generated OpenCL copier.
public sealed record OfficialKernelStep(int FormulaId,byte[] ParameterBlock,int AnalyticFunction,int DeType,string SourceHash,StepGate? Gate=null,Dictionary<string,string>? SourceParameters=null,int OfficialDeFunction=0,string? CoreContract=null):OrbitStep(Gate)
{
 public string? CustomCode {get;init;}
 public override string SourceKey=>"official-core/"+FormulaId;
 public void ValidateBinding(){if(FormulaId<=0||ParameterBlock is null||ParameterBlock.Length!=6384||AnalyticFunction is <0 or >7||DeType is <0 or >1||SourceHash is null||SourceHash.Length!=64||SourceHash.Any(c=>!Uri.IsHexDigit(c)))throw new ArgumentException("Invalid official core binding/ABI.");}
}
