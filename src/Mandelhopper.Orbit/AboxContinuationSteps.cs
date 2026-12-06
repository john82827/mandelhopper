// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record AsymmetricFoldStep(Vec4? Limits=null,Vec4? Offset=null,int Mask=7,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod1.cpp / asymmetric fold / Mandelbulber 2.34";}
public sealed record CylinderMetricStep(double HalfHeight=.5,double ZWeight=1,double Power=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod2.cpp / cylinder metric / Mandelbulber 2.34";}
public sealed record MetricSphereScaleStep(double Minimum=.25,double Maximum=1,int Metric=0,double Power=1,Vec4? Center=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod1.cpp, fractal_abox_mod2.cpp, fractal_abox_sphere4d.cpp / radius scaling / Mandelbulber 2.34";}
public sealed record SmoothAxisReflectStep(Vec4? Limits=null,double Sharpness=3,int Mask=7,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_smooth.cpp / logistic axis reflection / Mandelbulber 2.34";}
public sealed record RadiusAxisSeedStep(Axis Axis=Axis.W,double Scale=1,double Offset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_sphere4d.cpp / initial radius axis and captured seed / Mandelbulber 2.34";}
public sealed record ClampedReciprocalStep(double Minimum=0,double Maximum=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_tetra.cpp / bounded reciprocal radius / Mandelbulber 2.34";}

public sealed record FoldDeltaColorStep(Vec4? Weights=null,double SphereWeight=.2,double Scale=2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_smooth.cpp / weighted fold displacement and sphere scaling color / Mandelbulber 2.34";}
