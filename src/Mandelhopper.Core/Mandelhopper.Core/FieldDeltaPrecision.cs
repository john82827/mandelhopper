// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>Final-field Delta sampling, separate from iteration operations and DE selection.</summary>
public static class FieldDeltaPrecision {
 public const double NativeDefault=.1;
 public static void Validate(double value){if(!double.IsFinite(value)||value<1e-15||value>1e6||!float.IsFinite((float)value)||(float)value<=0)throw new ArgumentException("Delta Relative Step requires1e-15..1e6 as positive finite FLOAT32.");}
 public static FieldGraph Apply(FieldGraph field,double relative){field.Validate();Validate(relative);if(!field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any())throw new ArgumentException("Delta Precision needs editable Orbit Fields from UserObjects, Steps or Fract Scene. Apply after complete nine-slot assembly.");
  FieldNode Visit(FieldNode n)=>n switch{OrbitProgramFieldNode o=>o with{DeltaRelativeStep=relative},CameraDistanceFieldNode x=>x with{Input=Visit(x.Input)},FieldLimitNode x=>x with{Input=Visit(x.Input)},FieldTransformNode x=>x with{Input=Visit(x.Input)},FieldRepeatNode x=>x with{Input=Visit(x.Input)},FieldThicknessNode x=>x with{Input=Visit(x.Input)},BooleanFieldNode x=>x with{A=Visit(x.A),B=Visit(x.B)},_=>n};
  var result=field with{Root=Visit(field.Root)};result.Validate();return result;
 }
}
