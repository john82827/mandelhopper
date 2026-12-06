// SPDX-License-Identifier: GPL-3.0-or-later
using Mandelhopper.Core;
using Mandelhopper.Orbit;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.OfficialCore;
static class CompositionChecks
{
 public static void Run(Action<bool,string> check){
  using var engine=new OpenClMandelbulb(OpenClMandelbulb.EnumerateGpuDevices()[0],Console.WriteLine);
  var identity=OfficialFormulaSource.Create(1001,new Dictionary<string,string>{{"transf_addition_constant","0 0 0"}},false).Program;
  OrbitStep[] basics=[new TranslateStep(new(.2,-.3,.1,.04)),new AbsoluteStep(),new BoxFoldStep(.2,.4),new TgladFoldStep(new(.2,.3,.4)),new SphericalFoldStep(),new ScaleStep(-1.3,DerivativePolicy.MultiplyAbsolutePlusOne),new MatrixRotationStep(new(0,-1,0),new(1,0,0),new(0,0,1)),new SortPairStep(Axis.X,Axis.Z),new TetraPairStep(Axis.Y,Axis.Z),new ConditionalOffsetStep(Axis.X,.1,-.2),new CPixelStep(new(.2,.3,.4,.5)),new DerivativeAffineStep(1.3,.2),new EulerRotationStep(new(13,27,-31)),new IfsRotationStep(new(17,-23,29))];
  Vector4d[] seeds=[new(.31,-.27,.45),new(-.71,.33,-.21)];
  FieldGraph Field(OrbitProgram p)=>new(new OrbitProgramFieldNode(p,new(){AddConstant=false,MaximumIterations=1,Bailout=1e6,InitialW=.13},DistanceProfile.Linear));
  foreach(var step in basics){var p=new OrbitProgram().Append(step);var legacy=engine.EvaluateFieldGraph(seeds,Field(p));var shared=engine.EvaluateFieldGraph(seeds,Field(new OrbitProgram(p.Steps.Concat(identity.Steps))));
   for(int i=0;i<seeds.Length;i++)check((legacy[i].Z-shared[i].Z).Length<.001&&Math.Abs(legacy[i].Derivative-shared[i].Derivative)<.001,"shared/legacy basic operation parity "+step.GetType().Name+"/"+i);
  }
  var first=OfficialFormulaSource.Create(21,addConstant:false);var second=OfficialFormulaSource.Create(1001,new Dictionary<string,string>{{"transf_addition_constant","0.11 -0.07 0.03"}},false);
  HybridOrbitSlot[] slots=[new(first.Program,new(){AddConstant=false,Bailout=1e6,InitialW=.13},first.Distance,first.Color,Start:0,Stop:4,Repeats:2,Weight:.65),new(second.Program,new(){AddConstant=false,Bailout=1e6,InitialW=.13},second.Distance,second.Color,Start:1,Repeats:1)];
  var nine=NineHybridScene.Build(slots,iterations:6,delta:false,bailout:1e6);var padded=slots.Concat(Enumerable.Range(2,7).Select(_=>new HybridOrbitSlot(new(),new(),DistanceProfile.Linear,OrbitColorProfile.Default,Enabled:false))).ToArray();
  int[] schedule=NineHybridCode.Sequence(padded.Select((s,i)=>s.Descriptor(i)).ToArray(),6);var actual=engine.EvaluateFieldGraph(seeds,nine);
  for(int point=0;point<seeds.Length;point++){
   double[] z=[seeds[point].X,seeds[point].Y,seeds[point].Z,.13],state=new double[24];Array.Copy(z,0,state,1,4);Array.Copy(z,0,state,5,4);Array.Copy(z,0,state,9,4);state[13]=1;state[15]=1;state[17]=1000;state[18]=1;state[19]=2;state[21]=1;state[23]=1000;
   foreach(var (selected,i) in schedule.Select((n,i)=>(n,i))){var slot=slots[selected];var step=slot.Program.Steps.OfType<OfficialKernelStep>().Single();var values=step.SourceParameters!.Select(k=>Parameter(k.Key,k.Value)).Where(v=>v is not null).Cast<OfficialParameterValue>();using var core=new OfficialCoreContext(values);var old=z.ToArray();double oldDe=state[15],oldColor=state[21];state[0]=i;state[14]=Math.Sqrt(z.Sum(v=>v*v));core.Step(step.FormulaId,z,state);
    if(slot.Weight<1){double w=slot.Weight,len=Math.Sqrt(old.Sum(v=>v*v))*(1-w)+Math.Sqrt(z.Sum(v=>v*v))*w;var mid=old.Zip(z,(a,b)=>a*(1-w)+b*w).ToArray();double ml=Math.Sqrt(mid.Sum(v=>v*v));z=ml>0?mid.Select(v=>v/ml*len).ToArray():old;state[15]=state[15]*w+oldDe*(1-w);state[21]=state[21]*w+oldColor*(1-w);}
   }
   check((actual[point].Z-new Vector4d(z[0],z[1],z[2],z[3])).Length<.003&&Math.Abs(actual[point].Derivative-state[15])<.003,"shared nine-slot schedule/windows/weights/initial-W CPU parity "+point);
  }
  var normals=engine.EvaluateFieldNormals(seeds,nine,.0001);var masks=engine.EvaluateIterationFogMask(seeds,nine);
  check(normals.Length==seeds.Length&&normals.All(n=>double.IsFinite(n.X)&&double.IsFinite(n.Y)&&double.IsFinite(n.Z))&&masks.Length==seeds.Length,"official source normals and iteration-mask routes");
  var nineFull=Enumerable.Range(0,9).Select(i=>i==0?slots[0] with{Repeats=1,Weight=1}:slots[1] with{Start=0,Repeats=1}).ToArray();
  var full=NineHybridScene.Build(nineFull,iterations:9,delta:false,bailout:1e6);var fullSample=engine.EvaluateFieldGraph(seeds,full);
  var firstNative=first.Program.Steps.OfType<OfficialKernelStep>().Single();using var firstCore=new OfficialCoreContext(firstNative.SourceParameters!.Select(k=>Parameter(k.Key,k.Value)).Where(v=>v is not null).Cast<OfficialParameterValue>());
  for(int p=0;p<seeds.Length;p++){double[] z=[seeds[p].X,seeds[p].Y,seeds[p].Z,.13],state=new double[24];state[15]=1;state[14]=Math.Sqrt(z.Sum(v=>v*v));firstCore.Step(21,z,state);z[0]+=.11*8;z[1]-=.07*8;z[2]+=.03*8;check((fullSample[p].Z-new Vector4d(z[0],z[1],z[2],z[3])).Length<.003,"all nine parameter blocks retain alignment and identity "+p);}
  var frame=engine.RenderField(full,RayCamera.LookAt(new(4,-5,3),new(),9,7),9,7,new PreviewQuality(32,30),new BackgroundControls(Alpha:1),lighting:new LightingControls(CastShadows:false),ambientOcclusion:new AmbientOcclusionControls(Enabled:false));
  check(frame.Pixels.All(float.IsFinite),"nine full parameter blocks with complete render settings use global-buffer route");
  bool refused=false;try{OpenClEmitter.Kernel(identity,1,10);}catch(NotSupportedException){refused=true;}check(refused,"unbound diagnostic kernel explicitly refuses native payload");
  refused=false;try{NebulaShaderSource.Build(identity);}catch(NotSupportedException){refused=true;}check(refused,"Nebula explicitly gates unbound official payload");
 }
 static OfficialParameterValue? Parameter(string key,string text){
  var spec=FractSchema.Spec("fractal_1",key)!;double[] v;
  if(spec.Kind=="boolean")v=[text=="true"?1:0];else if(spec.Kind=="enum"){int index=Array.IndexOf(spec.Options,text);v=[index>=0?index:double.Parse(text,System.Globalization.CultureInfo.InvariantCulture)];}
  else{try{v=text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(x=>double.Parse(x.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture)).ToArray();}catch(FormatException){return null;}}
  if(v.Length is <1 or >4)return null;v=v.Concat(new double[4-v.Length]).ToArray();return new(key,v[0],v[1],v[2],v[3]);
 }
}
