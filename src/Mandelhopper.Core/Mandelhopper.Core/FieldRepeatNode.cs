// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>Periodic coordinate mapping of a complete field at this exact point in its transform chain.</summary>
public sealed record FieldRepeatNode(FieldNode Input,Vector4d Periods):FieldNode{
 public override void Validate(int depth=0){if(depth>64||Input is null)throw new ArgumentException("Field Repeat needs an input and depth<=64.");FieldSeedRepeat.Validate(Periods);Input.Validate(depth+1);if(HasMask(Input))throw new NotSupportedException("Repeat iteration fog masks separately.");}
 static bool HasMask(FieldNode n)=>n switch{PrimitiveFieldNode p=>p.Primitive.IterationFogMask,FieldRepeatNode r=>HasMask(r.Input),FieldTransformNode t=>HasMask(t.Input),FieldThicknessNode t=>HasMask(t.Input),BooleanFieldNode b=>HasMask(b.A)||HasMask(b.B),_=>false};
 internal override void Flatten(List<FieldNode> nodes){Input.Flatten(nodes);nodes.Add(this);}
 public static void EnsureRenderCompatibility(FieldGraph field,MaterialControls? material,SurfaceTextureControls? texture=null){if(field.Root.PostOrder().OfType<FieldRepeatNode>().Any()&&FractPlacementAdapter.HasCoordinateTextures(new CapturePreset(Material:material,Texture:texture))){if(TextureFractalizationControls.IsActive(material,texture)){TextureFractalizationControls.Ensure(field,material,texture);return;}if(SceneMaterialControls.UsesObjectImageCoordinates(field,new CapturePreset(Material:material,Texture:texture)))return;throw new NotSupportedException("Field Repeat coordinate textures without Texture Fractalization require a validated object-coordinate sampler; orbit palette coloring is supported.");}}
 public static FieldGraph Apply(FieldGraph field,Vector4d periods){field.Validate();FieldSeedRepeat.Validate(periods);if(!FieldSeedRepeat.Active(periods))return field;if(field.IterationFogMasks?.Count>0)throw new NotSupportedException("Field Repeat does not repeat auxiliary fog masks implicitly.");var result=field with{Root=new FieldRepeatNode(field.Root,periods)};result.Validate();return result;}
}
