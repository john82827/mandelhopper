// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Official shader_iridescence.cl view-direction distance/thickness model.</summary>
public sealed record IridescenceControls(bool Enabled=false,double Intensity=1,double SubsurfaceThickness=1){
 public void Validate(){if(!double.IsFinite(Intensity)||Intensity<1e-10||Intensity>1e15||!double.IsFinite(SubsurfaceThickness)||SubsurfaceThickness<1e-10||SubsurfaceThickness>1e15)throw new ArgumentException("Iridescence intensity and subsurface thickness require finite values1e-10..1e15.");}
}
