// SPDX-License-Identifier: GPL-3.0-or-later
using System.Linq;
namespace Mandelhopper.Core;
public static class OpticalTextureControls{
 public static bool Active(MaterialControls? m)=>m is not null&&(m.EffectiveTextureLayers.Any(t=>t.Enabled&&t.Type is TextureLayerType.Transparency or TextureLayerType.TransparencyAlpha)||m.SceneMaterials?.Entries.Any(e=>Active(e.Material))==true);
 // A transient motion policy, never a write to authored/source material values.
 public static MaterialControls ForMotion(MaterialControls m)=>m with{
  TextureLayers=m.TextureLayers?.Where(t=>t.Type is not(TextureLayerType.Transparency or TextureLayerType.TransparencyAlpha)).ToArray(),
  Transmission=m.Transmission is{} t?t with{ColorTexture=null,AlphaTexture=null}:null,
  SceneMaterials=m.SceneMaterials is{} table?table with{Entries=table.Entries.Select(e=>e with{Material=ForMotion(e.Material)}).ToArray()}:null
 };
}
