// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Mandelhopper.Core;
using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb
{
 private OpenClMandelbulb? nineAboxEngine;
 // Identity only: a single full-weight source must be selected at EVERY iteration.
 // The validated specialized layout is Mandelbox/Menger16. Other combinations stay generic.
 private static bool TryNineAboxSource(FieldGraph field,out FieldGraph source,out int layout)
 {
  source=field;layout=-1;
  if(field.Root is not OrbitProgramFieldNode n||!NineHybridCode.IsNine(n.Program)||n.Program.Steps[0] is not NineHybridHeaderStep{Delta:false} h)return false;
  if(h.GlobalFolds is{Active:true}||h.DistanceModes is{Active:true})return false;
  var descriptors=n.Program.Steps.Skip(1).Take(9).OfType<NineHybridDescriptorStep>().ToArray();if(descriptors.Length!=9||descriptors.Count(d=>d.Enabled)!=1)return false;
  var d=descriptors.Single(d=>d.Enabled);if(d.Weight!=1||d.Start!=0||d.Stop<n.Iteration.MaximumIterations-1||NineHybridCode.Sequence(descriptors,n.Iteration.MaximumIterations,h.RepeatFrom).Any(i=>i!=d.Slot))return false;
  var steps=n.Program.Steps.SkipWhile(s=>s is not NineHybridBeginStep b||b.Slot!=d.Slot).Skip(1).TakeWhile(s=>s is not NineHybridEndStep).ToArray();if(steps.Length==0)return false;
  var c=d.Constant??new();var m=d.Multiplier??new(1,1,1,1);source=field with{Root=n with{Program=new OrbitProgram(steps),Iteration=n.Iteration with{Julia=d.Julia,JuliaConstant=new(c.X,c.Y,c.Z,c.W),ConstantMultiplier=new(m.X,m.Y,m.Z,m.W)}}};
  layout=GetAboxProgramLayout(source);return layout==16;
 }
 private OpenClMandelbulb NineAboxEngine(int layout)
 {
  if(nineAboxEngine is not null&&nineAboxEngine.AboxProgramLayout!=layout){nineAboxEngine.Dispose();nineAboxEngine=null;}
  return nineAboxEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,true,layout));
 }
}
