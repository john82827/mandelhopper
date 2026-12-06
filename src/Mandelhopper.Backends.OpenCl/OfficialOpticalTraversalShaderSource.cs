// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
// ray_recursion.cl visits reflection before refraction. This also determines
// the random stream consumed by DE march jitter on subsequent optical paths.
internal static class OfficialOpticalTraversalShaderSource
{
 internal static string Build(string source)
 {
  const string anchor="start=origin;view=refracted;pathWeight=transWeight;mediumOffset=nextInside?(int)(c-sceneC):0;inside=nextInside;rayReflection=0;++rayDepth;";
  if(!source.Contains(anchor,StringComparison.Ordinal))throw new InvalidOperationException("Official optical traversal handoff missing.");
  const string first="""
if(pending>0&&rayDepths[pending-1]==rayDepth+1&&rayModes[pending-1]==1){
 int slot=pending-1;
 float3 reflectionStart=rayStarts[slot],reflectionView=rayDirections[slot],reflectionWeight=rayWeights[slot];
 int reflectionInside=rayInside[slot],reflectionMedium=rayMedium[slot];
 rayStarts[slot]=origin;rayDirections[slot]=refracted;rayWeights[slot]=transWeight;
 rayInside[slot]=nextInside;rayModes[slot]=0;rayDepths[slot]=rayDepth+1;rayMedium[slot]=nextInside?(int)(c-sceneC):0;
 start=reflectionStart;view=reflectionView;pathWeight=reflectionWeight;
 inside=reflectionInside;mediumOffset=reflectionMedium;rayReflection=1;++rayDepth;
}else{
""";
  return source.Replace(anchor,first+anchor+"}",StringComparison.Ordinal);
 }
}
