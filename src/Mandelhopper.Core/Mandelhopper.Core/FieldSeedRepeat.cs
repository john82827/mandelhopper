// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>One periodic mapping of each source's local initial point, before z/c initialization.</summary>
public static class FieldSeedRepeat {
 public static void Validate(Vector4d periods){if(!periods.IsFinite||periods.W!=0||new[]{periods.X,periods.Y,periods.Z}.Any(v=>!float.IsFinite((float)v)))throw new ArgumentException("Seed Repeat requires finite FLOAT32 XYZ periods; zero/negative axes remain unchanged.");}
 public static bool Active(Vector4d? p)=>p is{} r&&((float)r.X>0||(float)r.Y>0||(float)r.Z>0);
 public static void EnsureRenderCompatibility(FieldGraph field,CapturePreset preset){if(field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>Active(n.SeedRepeat))&&FractPlacementAdapter.HasCoordinateTextures(preset)){if(TextureFractalizationControls.IsActive(preset.Material,preset.Texture)){TextureFractalizationControls.Ensure(field,preset.Material,preset.Texture);return;}if(SceneMaterialControls.UsesObjectImageCoordinates(field,preset))return;throw new NotSupportedException("Seed Repeat surface-texture coordinates without Texture Fractalization are not yet validated; orbit palette coloring is supported.");}}
 public static Vector4d Wrap(Vector4d p,Vector4d r){Validate(r);float Axis(double coordinate,double period){float x=(float)coordinate,v=(float)period;return v>0?(((x-v*.5f)%v+v)%v)-v*.5f:x;}return new(Axis(p.X,r.X),Axis(p.Y,r.Y),Axis(p.Z,r.Z),p.W);}
 public static FieldGraph Apply(FieldGraph field,Vector4d periods){field.Validate();Validate(periods);var leaves=field.Root.PostOrder().Where(n=>n is not(FieldLimitNode or FieldTransformNode or FieldRepeatNode or FieldThicknessNode or BooleanFieldNode or CameraDistanceFieldNode)).ToArray();if(leaves.Length==0||leaves.Any(n=>n is not OrbitProgramFieldNode))throw new ArgumentException("Seed Repeat needs editable Orbit Fields; primitive/distance-only leaves cannot silently remain unwrapped. Mapping is in each source's local frame.");
  FieldNode Visit(FieldNode n)=>n switch{OrbitProgramFieldNode o=>o with{SeedRepeat=periods==new Vector4d()?null:periods},FieldLimitNode x=>x with{Input=Visit(x.Input)},FieldTransformNode x=>x with{Input=Visit(x.Input)},FieldRepeatNode x=>x with{Input=Visit(x.Input)},FieldThicknessNode x=>x with{Input=Visit(x.Input)},BooleanFieldNode x=>x with{A=Visit(x.A),B=Visit(x.B)},CameraDistanceFieldNode x=>x with{Input=Visit(x.Input)},_=>n};
  var result=field with{Root=Visit(field.Root)};result.Validate();return result;
 }
}
