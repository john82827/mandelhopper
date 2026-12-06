// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Threading;using System.Text.Json;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 string? randomPlacementKey;RandomLightPlacement? randomPlacement;
 /// <summary>Actual scene DE at official placement detail0, with the renderer FP32
 /// arithmetic. Candidate RNG/color order stays independent of dispatch batching.</summary>
 public double[] EvaluatePlacementDistances(System.Collections.Generic.IReadOnlyList<Vector4d> points,FieldGraph field){
  var ids=OfficialIds(field);if(ids.Length>0&&!OfficialMatches(ids,HasExtendedExitPolicy(field)))return GetOfficialEngine(ids,extendedExit:HasExtendedExitPolicy(field)).EvaluatePlacementDistances(points,field);
  if(!nineHybridProgram&&NineHybridScene.Contains(field))return GetNineEngine(field:field).EvaluatePlacementDistances(points,field);
  if(!spatialControlsProgram)return GetSpatialControlsEngine().EvaluatePlacementDistances(points,field);
  if(!linearDeOffsetProgram&&WantsLinearDeOffset(field))return GetLinearDeOffsetEngine().EvaluatePlacementDistances(points,field);
  if(!fieldLimitsProgram&&field.Root is FieldLimitNode)return GetFieldLimitsEngine().EvaluatePlacementDistances(points,field);
  field.Validate();ValidateProgramFamily(field);if(points.Count==0)return [];
  var input=points.SelectMany(p=>new[]{(float)p.X,(float)p.Y,(float)p.Z,(float)p.W}).ToArray();
  if(input.Any(v=>!float.IsFinite(v)))throw new ArgumentException("Random-light candidate exceeds finite FP32 coordinates.");
  return Execute("placement_probe",input,Pack(field).Concat(PackDeviceFieldGraph(field,15)).ToArray(),points.Count,points.Count).Select(x=>(double)x).ToArray();
 }
 static FieldNode PlacementGeometry(FieldNode n)=>n switch{
  CameraDistanceFieldNode c=>PlacementGeometry(c.Input),
  BooleanFieldNode b=>b with{A=PlacementGeometry(b.A),B=PlacementGeometry(b.B)},
  FieldTransformNode t=>t with{Input=PlacementGeometry(t.Input)},FieldRepeatNode r=>r with{Input=PlacementGeometry(r.Input)},
  FieldThicknessNode t=>t with{Input=PlacementGeometry(t.Input)},FieldLimitNode l=>l with{Input=PlacementGeometry(l.Input)},_=>n};
 AuxiliaryLightingControls? ResolveRandomLights(FieldGraph field,AuxiliaryLightingControls? lights,MaterialControls? material,SurfaceTextureControls? textures,CancellationToken cancellation){
  if(lights?.RandomDistribution is not{Enabled:true,Count:>0} controls)return lights;
  lights.Validate();
  RandomLightDistribution.EnsurePlacementCompatibility(lights,material,textures);
  var geometry=field with{Root=PlacementGeometry(field.Root)};string key=JsonSerializer.Serialize(new{geometry,controls});
  if(randomPlacementKey!=key||randomPlacement is null){
   var placed=RandomLightPlacementGenerator.Generate(controls,p=>{cancellation.ThrowIfCancellationRequested();return EvaluatePlacementDistances(p,geometry);},32,cancellation,(n,total)=>{if(n==total||n%32==0)initializationProgress?.Invoke($"Positioning random lights {n}/{total}; renderer FP32 scene DE");});
   cancellation.ThrowIfCancellationRequested();randomPlacement=placed;randomPlacementKey=key;
   if(placed.ForcedPlacements>0)initializationProgress?.Invoke($"Random lights: {placed.ForcedPlacements} positions reached official100001-trial fallback.");
  }
  return new AuxiliaryLightingControls(lights.Lights.Concat(randomPlacement.Lights).ToArray());
 }
}
