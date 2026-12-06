// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record BenesiOriginalSquareStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / image-backed compound elementary BenesiOriginalSquare";}
public sealed record SinusoidalAxisOffsetStep(int Axis=3,double Offset=0,double Divisor=1,double Amplitude=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / image-backed compound elementary SinusoidalAxisOffset";}
public sealed record CylindricalMapStep(double AngleScale=1,double ZScale=1,double Scale=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / image-backed compound elementary CylindricalMap";}
public sealed record SurfFoldSwitchStep(bool FoldZ=false,int Start=0,int Stop=250,double Limit=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / image-backed compound elementary SurfFoldSwitch";}
public sealed record OfficialDistancePolicyStep(bool Delta=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / image-backed compound elementary OfficialDistancePolicy";}
public sealed record EntryRadialDerivativeStep(double Factor=1,double Offset=1,double AddBefore=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / image-backed compound elementary EntryRadialDerivative";}
