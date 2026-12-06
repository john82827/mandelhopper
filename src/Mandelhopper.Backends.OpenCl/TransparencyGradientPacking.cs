// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class TransparencyGradientPacking{
 internal static bool Active(MaterialControls material,ColoringControls coloring){var layer=material.EffectiveGradientLayers.FirstOrDefault(x=>x.Type==MaterialGradientChannel.Transparency);return layer is not null?layer.Enabled&&layer.EffectiveGradient.Enabled:coloring.Enabled&&coloring.Gradient(MaterialGradientChannel.Transparency).Enabled;}
 internal static float[] Append(float[] constants,int graph,float[] gradient){int count=(int)Math.Abs(constants[graph]),root=graph+1+(count-1)*96;if(gradient.Length!=131||constants[root]!=11)throw new InvalidOperationException("Transparency gradient needs its material graph context.");if(constants.Length>16777215-132)throw new ArgumentException("Transparency gradient address exceeds exact FP32 range.");constants[root+62]=constants.Length;return constants.Concat(gradient).Append(0f).ToArray();}
}
