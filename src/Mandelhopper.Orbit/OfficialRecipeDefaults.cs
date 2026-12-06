// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public static class OfficialRecipeDefaults {
 public static OrbitRecipe Edit(OrbitRecipe r,params (int Index,OrbitStep Step)[] edits)=>r with{Program=new OrbitProgram(r.Program.Steps.Select((s,i)=>edits.FirstOrDefault(e=>e.Index==i) is var e&&e.Step!=null?e.Step:s).ToArray())};
 public static OrbitRecipe PowerThumbnail()=>Edit(Recipes.MandelbulbPower1234Neutral(),(2,new PowerSumDerivativeStep(new(1,2.2,1,1),10)),(3,new PolarPowerSumStep(new(1,2.2,1,1),10,Alternate:true)),(9,new DerivativeAffineStep(.7,.7)),(10,new CPixelStep(new())));
 public static OrbitRecipe V2Scene()=>Edit(Recipes.MandelbulbSinCosV2Neutral(),(4,new PolarBasisStep(Stages:6)),(5,new OrbitCaptureStep(1,true,Gate:new(false,0,250))),(7,new SnapshotBlendStep(Weights:new(.6,.6,0,0),Gate:new(true,0,250))),(8,new CachedTrigAxisStep(Gate:new(true,0,250))),(9,new CachedCylinderStep(Gate:new(true,1,250))),(10,new CachedTrigScaleStep(4,Gate:new(true,1,250))),(15,new DerivativeAffineStep(1.1,0)));
 public static OrbitRecipe V3Scene()=>Edit(Recipes.MandelbulbSinCosV3Neutral(),(1,new SignedAxisInsetStep(4,new(-.3,0,.1),new(true,0,250))),(2,new AngularRadiusStep(RadiusFactor:1.2,Amplitude:-.1,Gate:new(true,0,250))),(4,new PolarBasisStep(TargetStop:1,Stages:3)),(5,new OrbitCaptureStep(1,true,Gate:new(true,0,1))),(6,new CachedRadialScaleStep(new(true,0,1))),(7,new SnapshotBlendStep(Weights:new(.6,.4,1,1),Scaled:true,Gate:new(true,0,250))));
 public static OrbitRecipe Pupuku()=>Edit(Recipes.MandelbulbPupukuNeutral(),(4,new PowerDerivativeStep(2,Offset:2,PreserveRadius:true,AbsolutePower:true)),(5,new PolarCoordinateStep(2,2,2,PreserveW:true,LatitudeMix:new(0,1,0))),(7,new TranslateStep(new(.275397,-.00625,0))),(8,new ScaleStep(1.1,DerivativePolicy.MultiplyAbsolute,new(true,0,250))),(10,new WindowedLogDistanceStep(0,0,0)),(11,new CPixelStep(new())));
}
public static partial class Recipes {
 public static OrbitRecipe MandelbulbPupuku()=>OfficialRecipeDefaults.Pupuku();
 public static OrbitRecipe MandelbulbPower1234()=>OfficialRecipeDefaults.PowerThumbnail();
 public static OrbitRecipe MandelbulbSinCosV2()=>OfficialRecipeDefaults.V2Scene();
 public static OrbitRecipe MandelbulbSinCosV3()=>OfficialRecipeDefaults.V3Scene();
}
