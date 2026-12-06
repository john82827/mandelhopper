// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Orbit;
namespace Mandelhopper.Core;
public static class FieldGlobalFolds {
 public static FieldGraph Apply(FieldGraph field,GlobalFoldControls controls){field.Validate();controls.Validate();
  FieldNode Visit(FieldNode n)=>n switch{
   OrbitProgramFieldNode o=>o.Program.Steps.FirstOrDefault() is NineHybridHeaderStep h?o with{Program=new OrbitProgram(o.Program.Steps.Select((s,i)=>i==0?h with{GlobalFolds=controls.Active?controls:null}:s))}:throw new ArgumentException("Global Folds require a completed nine-slot orbit, including canonical one-slot official Fields."),
   FieldTransformNode t=>t with{Input=Visit(t.Input)},FieldRepeatNode t=>t with{Input=Visit(t.Input)},FieldLimitNode l=>l with{Input=Visit(l.Input)},
   FieldThicknessNode t=>t with{Input=Visit(t.Input)},CameraDistanceFieldNode t=>t with{Input=Visit(t.Input)},
   BooleanFieldNode b=>b with{A=Visit(b.A),B=Visit(b.B)},_=>throw new ArgumentException("Global Folds need Orbit Fields; other leaves cannot silently remain unchanged.")};
  var result=field with{Root=Visit(field.Root)};result.Validate();return result;
 }
 internal static FieldGraph Read(FractAccess a,FieldGraph field){bool box=a.B("box_folding"),sphere=a.B("spherical_folding");
  if(!box&&!sphere)return field;
  if(a.B("boolean_operators"))throw new NotSupportedException("Global folds combined with Boolean placement require separate coordinate/export validation; no folds are substituted.");
  var c=new GlobalFoldControls(box,box?a.D("box_folding_limit"):1,box?a.D("box_folding_value"):2,sphere,sphere?a.D("spherical_folding_inner"):.5,sphere?a.D("spherical_folding_outer"):1);
  return Apply(field,c);
 }
}
