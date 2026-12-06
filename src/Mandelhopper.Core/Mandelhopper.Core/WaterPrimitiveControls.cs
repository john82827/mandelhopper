// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Official independent water waves from primitives.cl. Object-coupled waves require scene-order state and are not approximated.</summary>
public sealed record WaterPrimitiveControls(double Length=.1,double RelativeAmplitude=.2,int Iterations=5,double AnimationSpeed=1,double ProgressionSpeed=1,int Frame=0){
 public void Validate(){if(!double.IsFinite(Length)||Length<=0||!double.IsFinite(RelativeAmplitude)||RelativeAmplitude<0||Iterations<1||Iterations>100||!double.IsFinite(AnimationSpeed)||!double.IsFinite(ProgressionSpeed)||Frame<0)throw new ArgumentException("Water needs positive finite wavelength, nonnegative amplitude/frame, finite speeds and1..100 iterations.");}
 public double Offset(Vector4d point){Validate();double amplitude=Length*RelativeAmplitude;if(point.Z>=amplitude*10)return 0;double phase=-AnimationSpeed*Frame*.1,x=point.X+phase*.05*(ProgressionSpeed*3-3),y=point.Y,waveX=0,waveY=0,p=1,p2=.05;
 for(int i=1;i<=Iterations;i++){double p3=p*p2,shift=phase/(i/2.697+1);double wx=Math.Sin(i+.4*waveX*p3+Math.Sin(.23*y/Length*p3+shift*.134*p3)+x/Length*p3+shift*p3)/p;double wy=Math.Cos(i+.4*waveY*p3+Math.Sin(x/Length*p3+shift*.0179*p3)+.23*y/Length*p3+shift*.023*p3)/p;waveX+=wx;waveY+=wy;p2+=(1-p2+.5*Math.Sin(shift*.0323))*.7;p*=1.872;}return (waveX+waveY)*amplitude;
 }
}
