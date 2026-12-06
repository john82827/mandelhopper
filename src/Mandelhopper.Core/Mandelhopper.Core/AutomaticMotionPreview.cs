// SPDX-License-Identifier: GPL-3.0-or-later
using Mandelhopper.Orbit;
using System;
using System.Linq;
namespace Mandelhopper.Core;
// New variants opt in explicitly. Existing fields keep their established policy.
// The first full moving frame measures render time, excluding initialization.
public sealed class AutomaticMotionPreview
{
 public const double ThresholdMilliseconds=400;
 public bool Enabled {get;private set;}
 public static bool FirstFrameLight(FieldGraph field)=>field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>NineHybridCode.IsNine(n.Program));
 public static bool Eligible(FieldGraph field)=>field.Root.PostOrder().OfType<FieldThicknessNode>().Any()||field.Root.PostOrder().OfType<OrbitProgramFieldNode>()
  .Any(n=>n.Program.Steps.Any(s=>s is NineHybridHeaderStep or HybridContextStep or OctopusMapStep or PairMagnitudeStep or TreeV2StopStep or TreeGeometryStep or NormalizedTrigPowerStep or QuadrayCaptureStep or PineSquareStep or MandelbarSquareStep));
 public void Reset()=>Enabled=false;
 public void Observe(bool eligible,bool cameraMotion,bool bootstrap,bool successful,double renderMilliseconds)
 {
  if(eligible&&cameraMotion&&!bootstrap&&successful&&double.IsFinite(renderMilliseconds)&&renderMilliseconds>ThresholdMilliseconds)Enabled=true;
 }
}
