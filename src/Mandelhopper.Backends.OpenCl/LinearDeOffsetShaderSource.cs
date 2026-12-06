// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class LinearDeOffsetShaderSource {
 internal static string Build(string source){const string from="else d=(profile==2?r-2:r)/de;";int at=source.IndexOf(from,StringComparison.Ordinal);if(at<0||source.IndexOf(from,at+from.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Linear DE Offset final-distance anchor drifted.");source=source[..at]+"else d=(profile==2?r-2:r-(profile==0?g[k+90]:0.0f))/(profile==0?fabs(de):de);"+source[(at+from.Length)..];const string guard="else if(de>0){if(profile==1)";int g=source.IndexOf(guard,StringComparison.Ordinal);if(g<0||source.IndexOf(guard,g+guard.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Linear DE Offset derivative guard drifted.");return source[..g]+"else if(de>0||(profile==0&&de!=0)){if(profile==1)"+source[(g+guard.Length)..];}
}
public sealed partial class OpenClMandelbulb {
 readonly bool linearDeOffsetProgram;OpenClMandelbulb? linearDeOffsetEngine;
 static bool WantsLinearDeOffset(FieldGraph field)=>field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>n.LinearDeOffset!=0||FieldLinearDeOffset.RequiresAbsoluteDerivative(n));
 OpenClMandelbulb GetLinearDeOffsetEngine()=>linearDeOffsetEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,nineHybridProgram,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,false,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,deltaPrecisionProgram,true,spatialControlsProgram,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
}
