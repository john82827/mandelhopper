// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;

// Selected examples use weight-one slots. This scheduler follows CreateSequence,
// including skipped slots, inclusive windows and repeat_from; not inner repeats.
public sealed record OfficialHybridScheduleStep(int A=1,int B=1,int C=0,Vec4? Starts=null,Vec4? Stops=null,int EnabledMask=3,int RepeatFrom=0,bool Delta=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 nine_fractals.cpp / weight-one three-slot CreateSequence";}
public sealed record OfficialHybridSlotBeginStep(int Slot=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Official selected formula slot; preserves shared orbit and auxiliary state";}
public sealed record OfficialHybridSlotEndStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Official slot block end; no constant or DE reset";}

public sealed record PreparedIfsPlaneFoldStep(Vec4 Direction,double Distance=0,double Intensity=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"kaleidoscopic_ifs / CPU-normalized official plane";}
public static partial class Recipes {
 public static HybridDefinition OfficialExampleHybrid(int index){
  if(index<156||index>160)throw new ArgumentException("Unknown official example Hybrid.");
  var b=new HybridBuilder();
  var schedule=index switch{156=>new OfficialHybridScheduleStep(2,1),157=>new(1,1),158=>new(4,250,Delta:true),159=>new(1,1),_=>new(2,3,1,EnabledMask:7)};
  string scene=index switch{156=>"Hybrid 1.fract",157=>"hybrid23.fract",158=>"hybrid005.fract",159=>"hybrid14.fract",_=>"hybrid002.fract"};
  b.Add("Official example schedule","nine_fractals.cpp / "+scene,(index==159?"CURATED DISPLAY CORRECTION 0.2.95: RA=1/RB=1 so Menger acts before Quaternion escape. Original official hybrid14 schedule20/250 is retained in the reference .fract, not this display default. Reused official formula maps are unchanged; shared orbit, no CSG; user/Rhino acceptance pending.":"ADDED reusable three-slot weight-one scheduler, matching consecutive outer iterations and inclusive slot windows. No Boolean Field composition. Official example parameters below; user/Rhino acceptance pending."),schedule,new HybridContextStep());
  void Slot(int slot,string name,string key,IEnumerable<OrbitStep> steps)=>b.Add(name,key,"REUSED editable elementary Steps from fractal_"+key+".cpp. Formula C policy stays in this slot. ADDED slot selection wrapper only; no intentional geometry change. Source example: "+scene,new[]{new OfficialHybridSlotBeginStep(slot)}.Cast<OrbitStep>().Concat(steps).Append(new OfficialHybridSlotEndStep()).ToArray());
  IEnumerable<OrbitStep> Box(double scale=2)=>Mandelbox(scale).Program.Steps;
  IEnumerable<OrbitStep> Bulb()=>MandelbulbPower2().Program.Steps;
  IEnumerable<OrbitStep> MengerSteps()=>Menger().Program.Steps.Select(s=>s is AbsoluteStep q?q with{W=true}:s);
  if(index==156){Slot(0,"Mandelbox slot","mandelbox",Box());Slot(1,"Mandelbulb Power2 slot","mandelbulb_power2",Bulb());}
  if(index==157){
   Slot(0,"Mandelbulb Power2 slot","mandelbulb_power2",Bulb());
   // Settings defaults have zero enabled planes, not UI Dodecahedron presets.
   // hybrid23 enables only plane2=(0,.707,-.707), normalized by sFractal.
   double h=1/Math.Sqrt(2);
   Slot(1,"Kaleidoscopic IFS slot","kaleidoscopic_ifs",new OrbitStep[]{new AbsoluteStep(false,true,true,false),new PreparedIfsPlaneFoldStep(new(0,h,-h),0,1),new ScaleStep(1,DerivativePolicy.MultiplyAbsolute),new IfsOffsetStep(new(1,0,0),1)});
  }
  if(index==158){
   Slot(0,"Mandelbox slot","mandelbox",Box());
   Slot(1,"Box Fold Bulb Pow2 slot","box_fold_bulb_pow2",new OrbitStep[]{new BoxFoldStep(2,4),new SphericalFoldStep(.25,1,InnerColor:0,OuterColor:0),new ComponentScaleStep(new(2,2,2,2)),new QuadraticBulbMapStep(),new AxisScaleStep(Axis.Z,10.74),new CPixelStep(new(1,1,1,1))});
  }
  if(index==159){
   // ID5 map preserves W and has DE*=2*entry radius. Not ID62 Quaternion3D.
   Slot(0,"Quaternion slot","quaternion",new OrbitStep[]{new PolynomialStep(PolynomialKind.QuaternionSquare3D),new CPixelStep(new(1,1,1,1))});
   Slot(1,"Menger slot","menger_sponge",MengerSteps());
  }
  if(index==160){Slot(0,"Mandelbox slot","mandelbox",Box(-.4));Slot(1,"Menger slot","menger_sponge",MengerSteps());Slot(2,"Mandelbulb Power2 slot","mandelbulb_power2",Bulb());}
  string name=index switch{156=>"Mandelbox + Mandelbulb Power2",157=>"Mandelbulb Power2 + Kaleidoscopic IFS",158=>"Mandelbox + Box Fold Bulb Pow2",159=>"Quaternion + Menger (Official)",_=>"Mandelbox + Menger + Mandelbulb Power2"};
  return b.Finish(name,index==157?DistanceProfile.Logarithmic:DistanceProfile.Linear,OrbitColorProfile.Default,index==158?10000:index==159?10:100,(index==159?"Official formula Steps / curated 1/1 display schedule; original reference20/250: ":"Official Mandelbulber 2.34 example ")+scene+". Raw settings defaults, not unrelated UI presets. Weight one, up to three slots; shared z/DE/C/state. Delta DE required for "+(schedule.Delta?"this example":"neither slot")+". Global Julia defaults: "+(index==156?"true, C=(-1,0,0)":index==157?"true, C=(-.9,0,0)":"false")+". Palette/lights/camera are supplied separately; live image acceptance pending.");
 }
}
