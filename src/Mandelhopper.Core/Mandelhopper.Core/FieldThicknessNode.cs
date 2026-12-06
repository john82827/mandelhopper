// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;
namespace Mandelhopper.Core;
// A custom DE level-set dilation. It is not a new official iteration formula.
public sealed record FieldThicknessNode(FieldNode Input,double Thickness=0,bool OptimizeBasicLeaves=true):FieldNode {
 public override void Validate(int depth=0){if(depth>64||Input is null||!double.IsFinite(Thickness)||Thickness<0||Thickness>float.MaxValue)throw new ArgumentException("Field thickness requires an input and finite nonnegative thickness.");Input.Validate(depth+1);}
 internal override void Flatten(List<FieldNode> nodes){Input.Flatten(nodes);nodes.Add(this);}
}
