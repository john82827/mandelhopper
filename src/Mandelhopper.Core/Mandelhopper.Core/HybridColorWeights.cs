// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>fractal_coloring.cl historic Hybrid branch; separate from Extra Coloring.</summary>
public sealed record HybridColorWeights(bool Enabled=false,double OrbitTrap=1,double Auxiliary=1,double RadiusDivDe=1)
{
 public void Validate(){foreach(double value in new[]{OrbitTrap,Auxiliary,RadiusDivDe})if(!double.IsFinite(value)||value<0||value>1e20)throw new ArgumentException("Hybrid color weights require finite values0..1e20.");}
}
