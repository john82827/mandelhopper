// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Orbit;
namespace Mandelhopper.Core;
public sealed record OrbitProgramFieldNode(OrbitProgram Program,IterationSettings Iteration,DistanceProfile Distance,OrbitColorProfile Color=OrbitColorProfile.Default,double RadiusColorFactor=0,RenderControls? MarchDefaults=null,int OfficialOutputFunction=0):FieldNode
{
 public int SceneMaterialId {get;init;}
 public double? DeltaRelativeStep {get;init;}
 public double LinearDeOffset {get;init;}
 public Vector4d? SeedRepeat {get;init;}
 public override void Validate(int depth=0){if(SceneMaterialId<0||SceneMaterialId>65535)throw new ArgumentException("Orbit material ID requires0(inherit) or1..65535.");if(depth>64||Program is null||Program.Steps.Count==0)throw new ArgumentException("Orbit Field requires a nonempty program and valid depth.");if(Program.Steps.OfType<NineHybridDescriptorStep>().Any(d=>d.Enabled&&!d.CheckForBailout)&&!Program.Steps.OfType<OfficialKernelStep>().Any())throw new NotSupportedException("Disabled per-slot bailout currently requires a source-backed official program; legacy Steps are not silently reinterpreted.");if(SeedRepeat is{} repeat)FieldSeedRepeat.Validate(repeat);Iteration.Validate();if(Iteration.AddConstant)throw new ArgumentException("Orbit Field uses explicit Add C Pixel steps; implicit addition must be disabled.");if(!Enum.IsDefined(Distance)||!Enum.IsDefined(Color)||!double.IsFinite(RadiusColorFactor))throw new ArgumentException("Invalid explicit DE/color profile.");if(DeltaRelativeStep is double relative)FieldDeltaPrecision.Validate(relative);FieldLinearDeOffset.Validate(LinearDeOffset);if(LinearDeOffset!=0&&!FieldLinearDeOffset.Supports(this))throw new ArgumentException("Nonzero Linear DE Offset requires completed analytic Linear-DE nine slots.");MarchDefaults?.Validate();OpenClEmitter.Body(Program);}
 internal override void Flatten(List<FieldNode> nodes)=>nodes.Add(this);
}
