// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record QuaternionMeanScale4Step(Vec4? Multiplier=null,double Blend=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"box_fold_quat / four-coordinate mean-scale derivative";}
public sealed record SphericalPowerPreserveWStep(double Power=2,double Alpha=0,double Beta=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"box_fold_bulb_v4 / asin-atan2 power map preserving W, zero derivative offset";}
public sealed record ProductsPreserveWStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"box_fold_quat / XYZ quadratic products with fixed arithmetic order, W retained";}
