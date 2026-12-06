// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Threading;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
// Worker-owned first-pass samples. Unknown pixels have alpha zero and cannot
// become foreground/world points. Build copies only completed samples for UI use.
internal sealed class PreviewTileDepthAccumulator{
 readonly int width,height;readonly float[] pixels;
 internal PreviewTileDepthAccumulator(int width,int height){this.width=width;this.height=height;pixels=new float[checked(width*height*8)];}
 internal void Add(RenderTile tile){if(tile.Width!=width||tile.Height!=height||tile.FirstRow<0||tile.Rows<1||tile.FirstRow>height-tile.Rows||tile.Pixels.Length!=width*tile.Rows*8)throw new ArgumentException("Invalid depth preview tile.");Array.Copy(tile.Pixels,0,pixels,tile.FirstRow*width*8,tile.Pixels.Length);}
 internal DepthPreviewData Build(RayCamera camera,CancellationToken token)=>DepthPreviewData.Build(new(width,height,pixels),camera,token);
}
