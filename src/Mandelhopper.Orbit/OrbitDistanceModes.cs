// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
/// <summary>Official common iteration-threshold and INTERIOR_MODE distance policies.</summary>
public sealed record OrbitDistanceModes(bool IterationThreshold=false,bool Interior=false,bool SlowShading=false){public bool Active=>IterationThreshold||Interior||SlowShading;}
