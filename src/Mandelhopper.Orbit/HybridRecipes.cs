// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;

public sealed record HybridSection(int First,int Count,string Name,string Source,string Notes);
public sealed record HybridDefinition(OrbitRecipe Recipe,IReadOnlyList<HybridSection> Sections);
public static partial class Recipes {
 public static HybridDefinition Hybrid(int index)=>index switch {
  146=>MandelboxMengerDefinition(),147=>BoxFoldBulbMengerDefinition(),148=>MandelbulbQuaternionDefinition(),
  149=>KleinDefinition(false),150=>KleinDefinition(true),>=151 and <=155=>CustomHybrid(index),>=156 and <=160=>OfficialExampleHybrid(index),>=161 and <=165=>ImageHybrid(index),>=166 and <=169=>Image99(index),>=170 and <=173=>FractalTransform100(index),_=>throw new ArgumentException("Unknown Hybrid.")};
 public static OrbitRecipe MandelboxMenger()=>Hybrid(146).Recipe;
 public static OrbitRecipe BoxFoldBulbMenger()=>Hybrid(147).Recipe;
 public static OrbitRecipe MandelbulbQuaternion()=>Hybrid(148).Recipe;
 public static OrbitRecipe AboxKlein()=>Hybrid(149).Recipe;
 public static OrbitRecipe AmazingSurfKlein()=>Hybrid(150).Recipe;
 // Display presets use official editable parameters, independently of raw
 // defaults used by the pinned-source oracle. Never rewrite saved Clusters.
 public static OrbitRecipe HybridDisplayPreset(int index){
  var definition=Hybrid(index);var recipe=definition.Recipe;
  if(index==146)recipe=recipe with{Program=new(recipe.Program.Steps.Select(s=>s switch{
   ScaleStep q=>q with{Factor=-2},
   StageRepeatBeginStep q=>q with{Count=1,Gate=q.Window with{Start=0}},
   HybridSeedAddStep q=>q with{Multiplier=new(1,1,1,0),Gate=new(q.Scope==0,0,1)},
   CPixelStep q=>q with{Gate=q.Window with{Enabled=false}},
   _=>s})),Coverage=recipe.Coverage+" User-selected curated preset: scale -2, one Menger pass from iteration 0. MODIFIED scheduling: original seed C is added before Menger only at iteration 0; per-pass and final outer C are disabled. This restores reflection symmetry without mirroring the Field. Full official thumbnail settings remain unavailable; this is not an exact thumbnail scene."};
  if(index==147){
   // Official formula/img/box_fold_bulb_menger.fract: box/sphere/scale
   // [0,1), power2 [1,2), Menger [2,250). Raw definition stays separate.
   recipe=recipe with{Program=new(recipe.Program.Steps.Select((s,i)=>{
    var section=definition.Sections.Single(a=>i>=a.First&&i<a.First+a.Count);
    var gate=s.Window;
    if(section.Name=="Box / sphere stage")gate=gate with{Stop=s is HybridSeedAddStep?11:1};
    if(section.Name=="Power-2 Bulb stage")gate=gate with{Start=1,Stop=2};
    if(section.Name=="Menger stage")gate=gate with{Start=2};
    s=s with{Gate=gate};
    return s switch{
     HybridRadialBoundStep q=>q with{DEScale=.6,CoordinateScale=.5,ZFactor=2.9,BoundOffset=1},
     ComponentScaleStep q when section.Name=="Power-2 Bulb stage"=>q with{Multiplier=new(.5,.5,.5,.5)},
     AxisScaleStep q=>q with{Factor=2.9},
     TranslateStep q when section.Name=="Power-2 Bulb stage"=>q with{Offset=new(0,0,2.775557561562891e-17)},
     HybridSeedAddStep q=>q with{Multiplier=new(-.2,0,-.7,0)},
     _=>s};
   })),Coverage=recipe.Coverage+" Display preset: official 2.16 thumbnail scene, box/sphere/scale [0,1), Bulb [1,2), Menger [2,250), bulb scale .5, Z factor 2.9, analytic DE scale .6. Legacy unused functionEnabledF does not enable internal C in 2.34."};
  }
  if(index==148){recipe=recipe with{Program=new(recipe.Program.Steps.Select((s,i)=>{
   if(i>=2&&i<=6)s=s with{Gate=s.Window with{Stop=2}};
   return s switch{QuaternionScaleBlendStep q=>q with{Multiplier=new(.671233,2,2)},TranslateStep q when i==6=>q with{Offset=new(0,.821918,0)},_=>s};
  })),Coverage=recipe.Coverage+" Display preset: official formula/img/mandelbulb_quat.fract, Quaternion stop 2, multiplier (.671233,2,2), offset (0,.821918,0). Disabled fractal_2 settings are not applied to this orbit."};}
  if(index==150)recipe=recipe with{Program=new(recipe.Program.Steps.Select(s=>s is MatrixEulerRotationStep r?r with{Degrees=new(15,25,10),Gate=r.Window with{Enabled=true}}:s)),Coverage=recipe.Coverage+" Display preset: Surf-phase XYZ rotation (15,25,10) degrees enabled; R=(0,0,0) removes its geometric effect; RE=False restores the raw disabled rotation."};
  return recipe;
 }
 sealed class HybridBuilder {
  public OrbitProgram Program=new();public List<HybridSection> Sections=[];
  public void Add(string name,string source,string notes,params OrbitStep[] steps){Sections.Add(new(Program.Steps.Count,steps.Length,name,source,notes));foreach(var s in steps)Program=Program.Append(s);}
  public HybridDefinition Finish(string name,DistanceProfile distance,OrbitColorProfile color,double bailout,string coverage)=>new(new(name,Program,distance,color,bailout,coverage),Sections);
 }
 static StepGate HG(bool enabled=true,int start=0,int stop=250)=>new(enabled,start,stop);
 static HybridDefinition KleinDefinition(bool surf){
  var b=new HybridBuilder();string key=surf?"amazing_surf_klein":"abox_klein";int phase=surf?8:15;
  var first=HG(stop:phase);var last=HG(start:phase);var off=HG(false,stop:phase);var inv=HG(false,stop:1);
  b.Add("Shared orbit context",key,"ADDED adapter: preserves original sample, persistent C and local C separately. No change to the official formula.",new HybridContextStep());
  b.Add("Optional sphere inversion",key,"REUSED Translate / Reciprocal Inversion / signed Scale. Before both phases; disabled in official raw defaults.",new TranslateStep(new(),inv),new ReciprocalInversionStep(1,inv),new TranslateStep(new(),inv),new ScaleStep(1,DerivativePolicy.MultiplySigned,inv));
  var fold=new List<OrbitStep>{new HybridSnapshotStep(0,first),new TgladFoldStep(new(1,1,1),true,true,!surf,!surf,first),new AxisPermutationStep(2,off)};
  if(surf){fold.Add(new TgladFoldStep(new(1,1,1),false,false,true,false,off));fold.Add(new AxisPermutationStep(1,off));}
  fold.Add(new HybridSnapshotStep(1,first));
  b.Add(surf?"Amazing Surf phase":"ABox phase",key,"REUSED Tglad and swaps. ABox includes W; Surf folds XY with optional Z. Windows are [0, phase). Snapshots include optional swaps.",fold.ToArray());
  b.Add("Shared variable scale",key,"ADDED capture adapter: exact actualScaleA recurrence, stores useScale for later coloring; disabled vary does not evaluate 0*NaN. Uses scaleState.y; exact GPU layouts mirror it in reserved state.boxScale across calls.",new CapturedVariableScaleStep(Minimum:0,Gate:first),new MatrixEulerRotationStep(new(),off),new TranslateStep(new(),first),new HybridColorStep(4,Gate:off));
  b.Add("Klein phase",key,"REUSED Tglad / signed Scale / Translate. Window [phase,N); shares DE and scale state. This definition uses Linear DE, not Pseudo Kleinian DE.",new TgladFoldStep(new(1,1,0),Gate:last),new ScaleStep(2,DerivativePolicy.MultiplySigned,last),new TranslateStep(new(),last));
  return b.Finish(surf?"Amazing Surf + Klein":"ABox + Klein",DistanceProfile.Linear,OrbitColorProfile.Default,100,"Official two-phase definition; native elementary operations, inversion, swaps, state recurrence, rotation and exact event coloring. No external C by default. Inversion's post-offset is additionConstant000-offset000; edit both translations together. Phase boundaries are linked on the public input; advanced internal controls remain editable.");
 }
 static HybridDefinition MandelboxMengerDefinition(){
  var b=new HybridBuilder();const string key="mandelbox_menger";
  b.Add("Shared orbit context",key,"ADDED original / persistent / per-body C storage and deferred color accumulator.",new HybridContextStep());
  b.Add("Mandelbox fold",key,"REUSED Box reflection. Rotated alternatives preserve conditional inverse rotation and are not gated by A. Select either unrotated or all three rotated helpers; never enable both branches.",
   new HybridSnapshotStep(0,HG()),new PlanarFoldStep(PlanarFoldKind.Box,new(1,1,1),new(2,2,2),7,HG()),new HybridSnapshotStep(1,HG()),new HybridColorStep(0,new(.03,.05,.07),Gate:HG()),
   new RotatedAxisFoldStep(0,ColorWeight:.03,Gate:new(false)),new RotatedAxisFoldStep(1,ColorWeight:.05,Gate:new(false)),new RotatedAxisFoldStep(2,ColorWeight:.07,Gate:new(false)));
  b.Add("Mandelbox sphere / scale",key,"REUSED radius-before-center fold, rotation and abs(scale)+1 DE. ADDED deferred sphere color; official color is committed after Menger.",
   new HybridSnapshotStep(2,HG()),new SphericalFoldStep(Gate:HG()),new HybridColorStep(2,Gate:HG()),new MatrixEulerRotationStep(new(),HG(false)),new ScaleStep(2,DerivativePolicy.MultiplyAbsolutePlusOne,HG()),new HybridSeedAddStep(Gate:new(false)));
  b.Add("Menger inner passes",key,"REUSED abs/sort/offset. ADDED timed repeat allows count=0, preserves DE/events. Per-body C is reset each outer iteration, then permuted each inner pass. Coordinate scale and DE multiplier are separate; DE multiplier = abs(scale3*scaleA1).",
   new StageRepeatBeginStep(1,HG()),new AbsoluteStep(true,true,true,true),new SortPairStep(Axis.X,Axis.Y),new SortPairStep(Axis.X,Axis.Z),new SortPairStep(Axis.Y,Axis.Z),new ComponentScaleStep(new(3,3,3,3)),new TranslateStep(new(-2,-2,0)),new ConditionalOffsetStep(Axis.Z,1,-2),new DerivativeAffineStep(3,0),new TranslateStep(new()),new HybridSeedAddStep(Scope:2,Gate:new(false)),new StageRepeatEndStep());
  b.Add("Official finalization",key,"REUSED optional analytic affine and outer C. ADDED deferred color flush at official position. Outer C uses Julia constant; internal C always uses original sample.",new DerivativeAffineStep(1,0,new(false)),new HybridColorStep(3),new CPixelStep(new(1,1,1,1)));
  return b.Finish("Mandelbox + Menger",DistanceProfile.Linear,OrbitColorProfile.ABox,100,"Official unrotated raw defaults and optional rotated elementary folds, timed inner repeat, separate C storage and deferred coloring. Native advanced parameters are independent: link geometry and matching DE/color controls when editing scale3, scaleA1, Z fold scale or sphere radii. Raw defaults are not claimed as recovered thumbnail settings.");
 }
 static HybridDefinition MandelbulbQuaternionDefinition(){
  var b=new HybridBuilder();const string key="mandelbulb_quat";var quat=HG(stop:1);var sym=HG(false);
  b.Add("Shared context / optional internal C",key,"ADDED original/persistent C adapter; internal C is distinct from final Julia/outer C.",new HybridContextStep(),new HybridSeedAddStep(Gate:HG(false,stop:1)));
  b.Add("Quaternion stage",key,"REUSED current-radius derivative, Products3D and component DE blend. ADDED Products3D precision adapter (avoids fused multiply/subtract drift on Intel), and explicit W reset: official quaternion map is 3D, not Quaternion4D. Default window [0,1).",new QuadraticRadiusStep(Offset:0,Gate:quat),new TriplexProductsStep(quat),new AxisResetStep(Gate:quat),new QuaternionScaleBlendStep(new(1,2,2),1,quat),new TranslateStep(new(),quat));
  b.Add("Optional sym4 stage",key,"REUSED magnitude sorting, sign alignment and quadratic map. ADDED unguarded metric/radial adapters preserve official 0/0 and pre-scale W; no epsilon/clamp change.",new QuadraticRadiusStep(Offset:0,Gate:sym),new UnguardedMetricScaleStep(new(1,1,1,0),sym),new MagnitudeSortPairStep(Axis.X,Axis.Z,sym),new MagnitudeSortPairStep(Axis.X,Axis.Y,sym),new MagnitudeSortPairStep(Axis.Y,Axis.Z,sym),new AlignAxisSignStep(Axis.X,Axis.Z,sym),new AlignAxisSignStep(Axis.X,Axis.Y,sym),new TriplexProductsStep(sym),new ComponentScaleStep(new(1,2,2,1),Gate:sym),new RestoreSnapshotWStep(sym),new TranslateStep(new(),sym),new UnguardedRadialOffsetStep(Gate:sym),new ScaleStep(1,DerivativePolicy.MultiplyAbsolute,sym));
  b.Add("Mandelbulb Multi stage",key,"REUSED optional rotation, timed per-axis abs and output swaps/signs. ADDED precise polar algebra with local axis correction, raw unguarded asin/acos and atan/atan2. Captures radius before abs; resets W at output.",new MatrixEulerRotationStep(new(),HG(false)),new HybridSnapshotStep(4,HG()),new AbsoluteStep(true,false,false,false,HG(false)),new AbsoluteStep(false,true,false,false,HG(false)),new AbsoluteStep(false,false,true,false,HG(false)),new MultiPolarMapStep(Gate:HG()),new AxisPermutationStep(2,HG(false)),new AxisPermutationStep(5,HG(false)),new ComponentScaleStep(new(1,1,1,1),Gate:HG(false)));
  b.Add("Official finalization",key,"REUSED final offset followed by outer C, exactly once per outer iteration.",new TranslateStep(new()),new CPixelStep(new(1,1,1,1)));
  return b.Finish("Mandelbulb + Quaternion",DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official windowed Quaternion and Multi Bulb; optional sym4, rotation, C, per-axis abs and post transforms. Output XZ swap uses permutation5; W is explicit. Raw settings are separate from historical icon settings.");
 }
 static HybridDefinition BoxFoldBulbMengerDefinition(){
  var b=new HybridBuilder();const string key="box_fold_bulb_menger";var on=HG();var off=HG(false);
  b.Add("Shared context",key,"ADDED snapshots and deferred color, separate original seed C.",new HybridContextStep());
  b.Add("Box / sphere stage",key,"REUSED XYZ Tglad, radius-before-center sphere, absolute derivative scale and optional C. Snapshots preserve fold-time zCol and sphere-time rrCol.",new TgladFoldStep(new(1,1,1),W:false,Gate:on),new HybridSnapshotStep(1,on),new HybridSnapshotStep(2,on),new SphericalFoldStep(Gate:on),new ScaleStep(1,DerivativePolicy.MultiplyAbsolute,on),new HybridSeedAddStep(Gate:off));
  b.Add("Optional Benesi / octo transforms",key,"REUSED basis conversion, abs, Tglad, tetra/sort and affine offset. ADDED unguarded metric scaling for exact official DE ratio; disabled in raw defaults.",new BenesiBasisStep(Gate:off),new AbsoluteStep(true,true,true,true,off),new UnguardedMetricScaleStep(new(3,3,3),off),new TgladFoldStep(new(1,1,1),Gate:off),new BenesiBasisStep(true,off),new TetraPairStep(Axis.X,Axis.Y,off),new TetraPairStep(Axis.X,Axis.Z,off),new SortPairStep(Axis.X,Axis.Y,Gate:off),new SortPairStep(Axis.X,Axis.Z,Gate:off),new AbsoluteStep(true,false,false,false,off),new AffineOffsetStep(new(1,0,0),2,Gate:off),new MatrixEulerRotationStep(new(),off));
  b.Add("Power-2 Bulb stage",key,"REUSED Classic power2 coordinate map; no AbsPower2 axis fix. ADDED configurable official derivative bound. Coordinate scale changes geometry only; DE bound already includes it. Offset precedes Z factor.",new HybridRadialBoundStep(Gate:on),new ComponentScaleStep(new(1,1,1,1),Gate:on),new QuadraticBulbMapStep(Gate:on),new TranslateStep(new(),on),new AxisScaleStep(Axis.Z,1,on));
  b.Add("Menger stage",key,"REUSED translation-before-abs, sort, scale and offset. Signed DE multiplier is applied after offsets. Default conditional Z; disable conditional step and enable alternate translation for unconditional mode.",new TranslateStep(new(),on),new AbsoluteStep(true,true,true,true,on),new SortPairStep(Axis.X,Axis.Y,Gate:on),new SortPairStep(Axis.X,Axis.Z,Gate:on),new SortPairStep(Axis.Y,Axis.Z,Gate:on),new ComponentScaleStep(new(3,3,3,3),Gate:on),new TranslateStep(new(-2,-2,0),on),new ConditionalOffsetStep(Axis.Z,1,-2,on),new TranslateStep(new(0,0,-2),off),new DerivativeAffineStep(3,0,on));
  b.Add("Official color finalization",key,"ADDED weighted fold and radius color evaluated from earlier snapshots, then committed once. All three color helpers must share the enable control; raw auxColor is disabled.",new HybridColorStep(1,new(.03,.05,.07),Gate:off),new HybridColorStep(5,Gate:off),new HybridColorStep(3,Gate:off));
  return b.Finish("Box Fold Bulb Menger",DistanceProfile.Logarithmic,OrbitColorProfile.Default,100,"Official raw stages plus native optional Benesi, octo, rotation and internal C. No outer C by default. Advanced stage windows, matching DE/color parameters and paired switches remain inside the editable Cluster; raw settings are not historical thumbnail recovery.");
 }
}
