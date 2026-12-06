// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
public enum OrbitTrapLightShape { Point, Line, Circle, Square, Sphere, Cube }
public sealed record OrbitTrapLightControls(bool Enabled=false, Vector4d? Center=null, OrbitTrapLightShape Shape=OrbitTrapLightShape.Point, Vector4d? RotationDegrees=null, double Size=1, double Thickness=1, bool RelativeCenter=false, int MinimumIteration=1, int MaximumIteration=2, double Intensity=1, double Visibility=1, double VisibilitySize=5, Vector4d? Color=null, bool Color2Enabled=false, Vector4d? Color2=null, bool Color3Enabled=false, Vector4d? Color3=null){
 public Vector4d EffectiveCenter=>Center??new(2,0,0); public Vector4d EffectiveRotationDegrees=>RotationDegrees??new();
 public Vector4d EffectiveColor=>Color??new(1,1,1,1);public Vector4d EffectiveColor2=>Color2??new(1,1,1,1);public Vector4d EffectiveColor3=>Color3??new(1,1,1,1);
 public void Validate(){if(!Enum.IsDefined(Shape)||!EffectiveCenter.IsFinite||!EffectiveRotationDegrees.IsFinite||!EffectiveColor.IsFinite||!EffectiveColor2.IsFinite||!EffectiveColor3.IsFinite||MinimumIteration<0||MaximumIteration<0||MinimumIteration>1000000||MaximumIteration>1000000)throw new ArgumentException("Invalid orbit trap light shape, vector or iteration interval.");foreach(double v in new[]{Size,Thickness,Intensity,Visibility,VisibilitySize})if(!double.IsFinite(v)||v<0||v>1e15)throw new ArgumentException("Orbit trap light values must be finite and nonnegative.");if(Thickness<=0||VisibilitySize<=0)throw new ArgumentException("Orbit trap thickness and visibility size must be positive.");}
}
