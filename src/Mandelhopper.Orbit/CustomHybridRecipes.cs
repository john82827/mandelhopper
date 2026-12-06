// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;

// Two-slot, weight-one shared-orbit templates; not official standalone formulas.
public sealed record HybridSlotBeginStep(int ARepeats=1,int BRepeats=1,int Slot=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Custom two-slot Hybrid schedule / consecutive outer iterations, not inner repeats";}
public sealed record HybridSlotEndStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Custom two-slot Hybrid schedule / block end";}
public static partial class Recipes {
 static HybridDefinition CustomHybrid(int index){
  var b=new HybridBuilder();
  OrbitRecipe a=index switch{151 or 155=>Mandelbulb(8),152=>Mandelbox(-2),153=>Quaternion3D(),154=>AmazingSurf(),_=>throw new ArgumentException("Unknown custom Hybrid.")};
  OrbitRecipe c=index switch{151 or 153 or 154=>Menger(),152=>Sierpinski(),155=>AmazingSurf(),_=>throw new ArgumentException("Unknown custom Hybrid.")};
  string name=index switch{151=>"Mandelbulb + Menger",152=>"Mandelbox + Sierpinski3D",153=>"Quaternion3D + Menger",154=>"Amazing Surf + Menger",_=>"Mandelbulb + Amazing Surf"};
  b.Add("Shared orbit / custom schedule","CUSTOM","CUSTOM template, not an upstream standalone formula. ADDED two-slot cyclic scheduler: RA consecutive A iterations then RB B iterations, repeat. Weight fixed at 1. Slot windows are independent half-open outer-iteration ranges; no fallback when a selected slot is disabled. Original Steps and auxiliary state remain shared.",new HybridContextStep());
  string Key(OrbitRecipe r)=>r.Name switch{"Mandelbulb"=>"mandelbulb","Mandelbox"=>"mandelbox","Quaternion3D"=>"quaternion3d","Amazing Surf"=>"amazing_surf","Menger"=>"menger_sponge",_=>"sierpinski3d"};
  void Slot(OrbitRecipe r,int slot){
   var steps=r.Program.Steps.ToList();
   // Curated XYZ orbit rotation exposes Surf curvature; no finished-Field rotation.
   if(r.Name=="Amazing Surf")steps=steps.Select(s=>s is EulerRotationStep q?q with{Degrees=new(15,25,10)}:s).ToList();
   // Quaternion3D recipe carries its official final C in LogRecipe.
   b.Add(r.Name+" slot",Key(r),"REUSED elementary formula Steps, including its own C policy. ADDED slot wrapper selects one formula per outer iteration. Surf default rotation 15/25/10 degrees is CUSTOM; RA/RB edit schedule, not geometry arrays. Internal advanced controls remain editable."+(r.Name=="Mandelbox"?" CUSTOM Box scale -2 replaces the raw +2 default.":""),new[]{new HybridSlotBeginStep(Slot:slot)}.Cast<OrbitStep>().Concat(steps).Append(new HybridSlotEndStep()).ToArray());
  }
  Slot(a,0);Slot(c,1);
  var distance=index is 151 or 153 or 155?DistanceProfile.Logarithmic:DistanceProfile.Linear;
  return b.Finish(name,distance,OrbitColorProfile.Default,100,"CUSTOM weight-one cyclic two-formula composition of existing official Steps. Shared z/DE/C/state; no Boolean union, no official thumbnail claim. Mixed DE is a curated estimator with scoped conservative marching; full multi-slot inclusive-stop/repeat-from/weight semantics are future work. Live Rhino acceptance pending.");
 }
}

