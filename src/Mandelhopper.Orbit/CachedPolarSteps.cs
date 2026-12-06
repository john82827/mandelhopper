// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record PolarBasisStep(double Power=9,Vec4? Angles=null,int Latitude=0,double Blend=1,int Output=0,bool SwapAzimuth=false,bool SwapYZ=false,int Stages=1,int TargetStart=0,int TargetStop=250,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"editable cached polar basis, snapshot or coordinate transform";}
public sealed record SnapshotBlendStep(int Slot=1,Vec4? Weights=null,bool Scaled=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"editable cached polar basis, snapshot or coordinate transform";}
public sealed record CachedTrigAxisStep(Axis Axis=Axis.Z,bool Cosine=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"editable cached polar basis, snapshot or coordinate transform";}
public sealed record CachedCylinderStep(bool SineZ=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"editable cached polar basis, snapshot or coordinate transform";}
public sealed record CachedTrigScaleStep(int Mask=0,bool Cosine=false,Vec4? Weights=null,bool Blend=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"editable cached polar basis, snapshot or coordinate transform";}
public sealed record CachedRadialScaleStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"editable cached polar basis, snapshot or coordinate transform";}
public sealed record SignedAxisInsetStep(int Mask=0,Vec4? Offset=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"editable cached polar basis, snapshot or coordinate transform";}
