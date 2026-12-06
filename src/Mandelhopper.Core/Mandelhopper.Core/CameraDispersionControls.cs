// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Primary MC wavelength sampling, camera ray dispersion and matching refractive IOR.</summary>
public sealed record CameraDispersionControls(bool Enabled=false,double DispersionGain=1,double CameraDispersion=1){
 public void Validate(){if(!double.IsFinite(DispersionGain)||DispersionGain<1e-15||DispersionGain>1000||!double.IsFinite(CameraDispersion)||CameraDispersion<1e-15||CameraDispersion>1000)throw new ArgumentException("MC camera dispersion gain and camera strength require finite values1e-15..1000.");}
}
