// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;using System.Threading;
namespace Mandelhopper.Core;
public enum RandomLightColoring {Random,Single,Two,Distance}
/// <summary>Reusable lights.cpp distribution controls, independent of the
/// distance sampler. Renderer integration must supply its actual scene DE.</summary>
public sealed record RandomLightDistribution(bool Enabled=false,int Count=20,int Seed=1234,Vector4d? Center=null,double Radius=3,double MaximumSurfaceDistance=.1,double Intensity=1,double Size=.1,double Visibility=1,double SoftShadowCone=1,bool Penetrating=true,bool CastShadows=true,RandomLightColoring Coloring=RandomLightColoring.Random,Vector4d? Color1=null,Vector4d? Color2=null){
 public Vector4d EffectiveCenter=>Center??new();public Vector4d EffectiveColor1=>Color1??new(1,1,1,1);public Vector4d EffectiveColor2=>Color2??new(1,1,1,1);
 public static void EnsurePlacementCompatibility(AuxiliaryLightingControls? lights,MaterialControls? material,SurfaceTextureControls? textures){
  if(lights?.RandomDistribution is not{Enabled:true,Count:>0})return;
  lights.Validate();var materials=(material?.SceneMaterials?.Entries.Select(e=>e.Material)??Enumerable.Empty<MaterialControls>()).Prepend(material??new());
  if(materials.Any(m=>SceneMaterialControls.HasDisplacement(m)||m.TextureLayers?.Any(l=>l.Enabled&&l.Type==TextureLayerType.Displacement)==true)||textures?.DisplacementEnabled==true)throw new NotSupportedException("Random-light placement with displaced surfaces requires the matching displacement sampler; it is not replaced by undisplaced geometry.");
 }
 public void Validate(){if(Count<0||Count>99999||Seed<0||Seed>99999||!EffectiveCenter.IsFinite||EffectiveCenter.W!=0||!EffectiveColor1.IsFinite||!EffectiveColor2.IsFinite||!Enum.IsDefined(Coloring)||!double.IsFinite(SoftShadowCone)||SoftShadowCone<0||SoftShadowCone>1e10||new[]{Radius,MaximumSurfaceDistance,Intensity,Size,Visibility}.Any(x=>!double.IsFinite(x)||x<1e-15||x>1e15))throw new ArgumentException("Random Light Distribution requires count0..99999, seed0..99999, finite colors/center and positive official size/radius/intensity ranges.");}
}
public sealed record RandomLightPlacement(AuxiliaryLightControls[] Lights,int DistanceEvaluations,int ForcedPlacements);
public static class RandomLightPlacementGenerator{
 // The callback is explicitly injected: this module cannot replace the source
 // scene with a proxy sphere, a different DE, or a placement bounding box.
 public static RandomLightPlacement Generate(RandomLightDistribution controls,Func<IReadOnlyList<Vector4d>,double[]> sampleDistance,int batchSize=32,CancellationToken cancellation=default,Action<int,int>? progress=null){
  controls.Validate();if(batchSize<1||batchSize>128)throw new ArgumentOutOfRangeException(nameof(batchSize));if(!controls.Enabled||controls.Count==0)return new([],0,0);if(sampleDistance is null)throw new ArgumentNullException(nameof(sampleDistance));
  var first=FloatColor(controls.EffectiveColor1);var second=FloatColor(controls.EffectiveColor2);var rng=new OfficialLightRandom((uint)controls.Seed);var lights=new List<AuxiliaryLightControls>(controls.Count);int evaluations=0,forced=0;
  for(int light=0;light<controls.Count;light++){
   int trials=0;double radius=1,distance=0;Vector4d position=new();bool found=false;
   while(!found){
    cancellation.ThrowIfCancellationRequested();int count=Math.Min(batchSize,100001-trials);var probe=rng.Copy();var points=new Vector4d[count];var thresholds=new double[count];double candidateRadius=radius;
    for(int i=0;i<count;i++){points[i]=controls.EffectiveCenter+new Vector4d(probe.Between(-1,1),probe.Between(-1,1),probe.Between(-1,1))*controls.Radius*candidateRadius;if((trials+i+1)%100==0)candidateRadius*=1.01;thresholds[i]=controls.MaximumSurfaceDistance*candidateRadius;}
    var values=sampleDistance(points);if(values is null||values.Length!=count)throw new ArgumentException("Random-light distance sampler must return one result per candidate.");evaluations+=count;int used=count;
    for(int i=0;i<count;i++){if(!double.IsFinite(values[i]))throw new InvalidOperationException("Random-light distance sampler returned a nonfinite value; original scene is not substituted.");bool limit=trials+i+1>100000;if(values[i]>0&&values[i]<thresholds[i]||limit){used=i+1;position=points[i];distance=values[i];found=true;if(limit)forced++;break;}}
    rng.Advance(used*3);for(int i=0;i<used;i++){trials++;if(trials%100==0)radius*=1.01;}
   }
   Vector4d color;
   switch(controls.Coloring){
    case RandomLightColoring.Random:
     // Pinned official GCC build evaluates the sRGBFloat constructor arguments
     // right-to-left. Keep draw order separate from the eventual RGB order.
     float blue=(float)rng.Inclusive(20000,100000),green=(float)rng.Inclusive(20000,100000),red=(float)rng.Inclusive(20000,100000);double ratio=1.0/Math.Max(red,Math.Max(green,blue));color=new((float)(red*ratio),(float)(green*ratio),(float)(blue*ratio),1);break;
    case RandomLightColoring.Single:color=first;break;
    case RandomLightColoring.Two:double k=rng.Inclusive(0,10000)/10000.0;color=Blend(second,first,k);break;
    case RandomLightColoring.Distance:color=Blend(first,second,distance/controls.MaximumSurfaceDistance);break;
    default:throw new ArgumentOutOfRangeException();
   }
   double limited=Math.Max(.1*controls.MaximumSurfaceDistance,distance);double intensity=(float)((float)controls.Intensity*limited*limited);
   lights.Add(new AuxiliaryLightControls(Position:position,UseTargetPoint:false,Color:color,Intensity:intensity,Size:(float)controls.Size,SoftShadowConeDegrees:(float)controls.SoftShadowCone,Penetrating:controls.Penetrating,CastShadows:controls.CastShadows){Visibility=(float)controls.Visibility});
   progress?.Invoke(light+1,controls.Count);
  }
  return new(lights.ToArray(),evaluations,forced);
 }
 static Vector4d FloatColor(Vector4d c)=>new((float)c.X,(float)c.Y,(float)c.Z,1);
 static Vector4d Blend(Vector4d a,Vector4d b,double k)=>new((float)((1-k)*a.X+k*b.X),(float)((1-k)*a.Y+k*b.Y),(float)((1-k)*a.Z+k*b.Z),1);
}
