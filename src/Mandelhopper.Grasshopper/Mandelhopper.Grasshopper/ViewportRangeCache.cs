// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
// Rendered depth bounds may change Rhino's clipping planes on every redraw.
// Bind the range to a ray camera, never to each progressively displayed image.
internal sealed class ViewportRangeCache{
 RayCamera? camera;double range;
 internal double Resolve(RayCamera view,bool reset,Func<double> read){if(!reset&&camera==view&&double.IsFinite(range)&&range>0)return range;double next=read();if(!double.IsFinite(next)||next<=0)throw new ArgumentException("Positive viewport range required.");camera=view;return range=next;}
}
