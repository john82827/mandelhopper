// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>One transient eye pass, sharing the original base camera for ray-dependent offsets.</summary>
public sealed record StereoEyeSample(int Eye,double Distance,double Correction,bool SwapEyes=false){
 public void Validate(){if(Eye<0||Eye>1||!double.IsFinite(Distance)||Distance<1e-15||Distance>1e15||!double.IsFinite(Correction)||Correction<0||Correction>10)throw new ArgumentException("Invalid native stereo eye sample.");}
}
