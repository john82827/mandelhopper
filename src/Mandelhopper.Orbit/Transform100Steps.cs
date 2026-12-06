// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record AbsAddConditionalStep(Vec4? Offset=null,Vec4? Scale=null,int Mask=7,double DEScale=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_abs_add_conditional";}
public sealed record AbsAddMulti4DStep(Vec4? Positive=null,Vec4? Negative=null,Vec4? Scale=null,Vec4? Offset=null,int PositiveMask=15,int NegativeMask=15,bool Analytic=false,double DEScale=1,double DEOffset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_abs_add_multi4d; official W negative branch follows Z enable";}
public sealed record AddConstantMod1Step(Vec4? Offset=null,Vec4? Constant=null,int Mode=0,double SquareScale=1,double Amount=1,int Start=0,int Stop=250,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_add_constant_mod1";}
public sealed record DiagonalFoldStep(int Mask=1,bool Windowed=false,Vec4? Starts=null,Vec4? Stops=null,bool Analytic=false,double DEScale=1,double DEOffset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_diagonal_fold";}
