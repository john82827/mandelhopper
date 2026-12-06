// SPDX-License-Identifier: GPL-3.0-or-later
using Mandelhopper.Core;
using Mandelhopper.Orbit;
using Mandelhopper.Backends.OpenCl;
using System.Text.Json;

if(args.Contains("--core-family-only")){
 var coreRecipes=new[]{Recipes.JosKleinian(),Recipes.MandalayBox(),Recipes.PseudoKleinian(),Recipes.ScatorPower2(),Recipes.SphereTree(),Recipes.Mandelbulb()};
 var rows=new List<object>();Directory.CreateDirectory("artifacts/core-family");
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices()){
  using var gpu=new OpenClMandelbulb(device);
  foreach(var recipe in coreRecipes)foreach(var zoom in new[]{.6,1.0,1.8}){
   const int width=96,height=72;
   var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=64,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));

   if(zoom==1){
    var points=new Vector4d[]{new(.3,.2,.1),new(2,1,.5),new(-1.4,.7,.2),new(.51,.03,.02)};
    var samples=gpu.EvaluateFieldGraph(points,field);if(samples.Any(x=>!double.IsFinite(x.Distance)))throw new Exception("Invalid new core Field distance.");
    var normals=gpu.EvaluateFieldNormals(points,field,.001);if(normals.Any(x=>!x.IsFinite))throw new Exception("Invalid new core surface normal.");
    var primitive=new FieldGraph(new PrimitiveFieldNode(new ScenePrimitive{Enabled=true,Kind=PrimitiveKind.Sphere,Dimensions=new(1,1,1)}));
    foreach(var operation in new[]{CsgOperation.Intersection,CsgOperation.Subtraction}){
     var boolean=FieldGraphComposer.Boolean(field,primitive,operation);if(gpu.EvaluateFieldGraph(points,boolean).Any(x=>!double.IsFinite(x.Distance)))throw new Exception("Invalid Boolean distance.");
    }
    var handle=typeof(OpenClMandelbulb).GetField("program",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;var programBefore=(IntPtr)handle.GetValue(gpu)!;
    var edited=new FieldGraph(new OrbitProgramFieldNode(recipe.Program.Append(new TranslateStep(new(.125,.07,-.03))),new(){MaximumIterations=64,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
    gpu.EvaluateFieldGraph(points,edited);if((IntPtr)handle.GetValue(gpu)! !=programBefore)throw new Exception("Slider edit compiled a kernel.");
    if(recipe.Name=="Mandelbulb"){
     var legacy=new FieldGraph(new MandelbulbFieldNode(new(8),new(){MaximumIterations=64,Bailout=10,AddConstant=true}));
     var official=gpu.EvaluateFieldGraph(points,legacy);if(samples.Zip(official).Any(x=>Math.Abs(x.First.Distance-x.Second.Distance)>.002*Math.Max(1,Math.Abs(x.Second.Distance))))throw new Exception("Shared interpreter changed existing Mandelbulb DE.");
    }
   }
   var controls=FieldMarchProfile.ForProgram(recipe.Program);
   var camera=RayCamera.LookAt(new Vector4d(2,-3,1.5)*zoom,new(0,0,0),width,height);
   var watch=System.Diagnostics.Stopwatch.StartNew();
   var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(256,100,DeFactor:controls.DeFactor,PolynomialDistanceMethod:controls.PolynomialDistanceMethod),coloring:new ColoringControls(enabled:true),rowsPerDispatch:8);
   if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid core render: "+recipe.Name+" / "+zoom+" / "+device.Name);
   if(zoom==1&&device.Name.Contains("NVIDIA")){
    using var bitmap=new System.Drawing.Bitmap(width,height);
    for(int y=0;y<height;y++)for(int x=0;x<width;x++){int k=(y*width+x)*8;int C(float v)=>(int)(Math.Clamp(float.IsFinite(v)?v:0,0,1)*255);bitmap.SetPixel(x,y,System.Drawing.Color.FromArgb(C(frame.Pixels[k]),C(frame.Pixels[k+1]),C(frame.Pixels[k+2])));}
    bitmap.Save("artifacts/core-family/"+recipe.Name+".png",System.Drawing.Imaging.ImageFormat.Png);
   }
   var row=new{gpu=device.Name,recipe=recipe.Name,zoom,hits=frame.HitCount,renderMs=watch.Elapsed.TotalMilliseconds,de=controls.DeFactor,fieldNormalBooleanProbe=zoom==1,sliderKeepsKernel=zoom==1};rows.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
  }
 }
 File.WriteAllText("artifacts/core-family/render-validation.json",JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Contains("--newton-preview-cost"))
{
 var recipe=Recipes.NewtonPow3();var controls=new PreviewControls();
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=controls.DynamicIterations,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
 const int width=792,height=435;
 var previewRecords=new List<object>();
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  foreach(var zoom in new[]{.6,1.0,1.7})foreach(var method in new[]{PolynomialDistanceMethod.OfficialAnalytic,PolynomialDistanceMethod.FastDelta})
  {
   var eye=new Vector4d(4.604873895821537,2.958915739988119,2.425430640487298)*zoom;var camera=RayCamera.LookAt(eye,eye+new Vector4d(-.7900704376766683,-.4824040922592645,-.3782525548901328),width,height);
   var times=new List<double>();
   for(int pass=0;pass<3;pass++)
   {
    var watch=System.Diagnostics.Stopwatch.StartNew();var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(controls.DynamicSteps,100,DeFactor:.5,FastVolumetricFog:true,PolynomialDistanceMethod:method),rowsPerDispatch:controls.NewtonTileRows);
    if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid dynamic Newton frame.");times.Add(watch.Elapsed.TotalMilliseconds);
   }
   times.Sort();var row=new{device=device.Name,zoom,method=method.ToString(),width,height,medianMs=times[1]};previewRecords.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
  }
 }
 Directory.CreateDirectory("artifacts");File.WriteAllText("artifacts/newton-preview-cost.json",JsonSerializer.Serialize(previewRecords,new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Contains("--newton-distance-sweep"))
{
 var recipe=Recipes.NewtonPow3();
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=250,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
 var eye=new Vector4d(4.604873895821537,2.958915739988119,2.425430640487298);
 var direction=new Vector4d(-0.7900704376766683,-0.4824040922592645,-0.3782525548901328);
 const int width=480,height=264;
 Directory.CreateDirectory("artifacts/newton-distance-sweep");
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  var sweepMasks=new Dictionary<(double,PolynomialDistanceMethod,double),bool[]>();
  foreach(var zoom in new[]{.6,1.0,1.7})foreach(var method in new[]{PolynomialDistanceMethod.OfficialAnalytic,PolynomialDistanceMethod.FastDelta,PolynomialDistanceMethod.OfficialDelta})foreach(var factor in method==PolynomialDistanceMethod.OfficialDelta?new[]{1.0,.5,.25}:new[]{1.0})
  {
   var camera=RayCamera.LookAt(eye*zoom,eye*zoom+direction,width,height);
   var watch=System.Diagnostics.Stopwatch.StartNew();
   var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(512,100,DeFactor:factor,PolynomialDistanceMethod:method),material:new MaterialControls(PlasticSpecular:false,Metallic:false),rowsPerDispatch:16);
   if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid distance-sweep frame.");
   sweepMasks[(zoom,method,factor)]=Enumerable.Range(0,width*height).Select(i=>frame.Pixels[i*8+4]>=0).ToArray();
   if(device.Name.Contains("NVIDIA"))
   {
    using var bitmap=new System.Drawing.Bitmap(width,height);
    for(int y=0;y<height;y++)for(int x=0;x<width;x++){int k=(y*width+x)*8;bitmap.SetPixel(x,y,frame.Pixels[k+4]<0?System.Drawing.Color.White:System.Drawing.Color.FromArgb((int)(255*Math.Clamp(frame.Pixels[k],0,1)),(int)(255*Math.Clamp(frame.Pixels[k+1],0,1)),(int)(255*Math.Clamp(frame.Pixels[k+2],0,1))));}
    bitmap.Save($"artifacts/newton-distance-sweep/{zoom}-{method}-{factor}.png");
   }
   Console.WriteLine($"SWEEP {device.Name} zoom={zoom} method={method} DE={factor} hits={frame.HitCount} render={watch.ElapsedMilliseconds}ms");
  }
  foreach(var zoom in new[]{.6,1.0,1.7})
  {
   var half=sweepMasks[(zoom,PolynomialDistanceMethod.OfficialDelta,.5)];var quarter=sweepMasks[(zoom,PolynomialDistanceMethod.OfficialDelta,.25)];var fast=sweepMasks[(zoom,PolynomialDistanceMethod.FastDelta,1.0)];
   int count=half.Count(x=>x),difference=half.Zip(quarter).Count(x=>x.First!=x.Second);
   if(count<fast.Count(x=>x)*.9||difference>Math.Max(10,count*.01))throw new Exception("Newton traversal lost its surface or has not converged across DE factors.");
   Console.WriteLine($"PASS traversal {device.Name} zoom={zoom}: DE .5/.25 mask difference {difference} pixels");
  }
 }
 return;
}
if(args.Contains("--newton-dynamic"))
{
 var recipe=Recipes.NewtonPow3();
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=96,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
 const int width=768,height=432;
 var camera=RayCamera.LookAt(new(2.75,-3.85,2.2),new(0,0,0),width,height);
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  foreach(var method in new[]{PolynomialDistanceMethod.OfficialDelta,PolynomialDistanceMethod.FastDelta})
  {
   var times=new List<double>();
   for(int pass=0;pass<3;pass++)
   {
    var watch=System.Diagnostics.Stopwatch.StartNew();
    var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(160,50,PolynomialDistanceMethod:method),rowsPerDispatch:2);
    if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception($"Invalid Newton dynamic render: {device.Name} {method}");
    times.Add(watch.Elapsed.TotalMilliseconds);
    Console.WriteLine($"Newton dynamic {device.Name}, method={method}, pass={pass}, hits={frame.HitCount}, ms={times[^1]:0}");
   }
   times.Sort();Console.WriteLine($"Newton dynamic median {device.Name} {method}: {times[1]:0} ms");
  }
 }
 return;
}
if(args.Contains("--newton-analytic-probe"))
{
 var recipe=Recipes.NewtonPow3();
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=96,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
 const int width=768,height=432;
 var camera=RayCamera.LookAt(new(2.75,-3.85,2.2),new(0,0,0),width,height);
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  foreach(double factor in new[]{1.0,0.5,0.25})
  {
   var watch=System.Diagnostics.Stopwatch.StartNew();
   var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(160,50,DeFactor:factor,PolynomialDistanceMethod:PolynomialDistanceMethod.OfficialAnalytic),rowsPerDispatch:2);
   if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid Newton analytic probe.");
   Console.WriteLine($"Newton analytic {device.Name}, DE={factor}, hits={frame.HitCount}, ms={watch.Elapsed.TotalMilliseconds:0}");
  }
 }
 return;
}
if(args.Contains("--newton-interactive"))
{
 var recipe=Recipes.NewtonPow3();
 const int width=768,height=432;
 var camera=RayCamera.LookAt(new(2.75,-3.85,2.2),new(0,0,0),width,height);
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  foreach(var setting in new[]{(iterations:96,steps:160,detail:1.0),(iterations:64,steps:96,detail:1.5),(iterations:48,steps:64,detail:2.0)})
  {
   var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=setting.iterations,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
   var watch=System.Diagnostics.Stopwatch.StartNew();
   var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(setting.steps,50,DetailLevel:setting.detail,PolynomialDistanceMethod:PolynomialDistanceMethod.FastDelta),rowsPerDispatch:2);
   if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid Newton interactive probe.");
   Console.WriteLine($"Newton interactive {device.Name}, N={setting.iterations}, steps={setting.steps}, detail={setting.detail}, hits={frame.HitCount}, ms={watch.Elapsed.TotalMilliseconds:0}");
  }
 }
 return;
}
if(args.Contains("--newton-tiles"))
{
 var recipe=Recipes.NewtonPow3();
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=96,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
 const int width=768,height=432;
 var camera=RayCamera.LookAt(new(2.75,-3.85,2.2),new(0,0,0),width,height);
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  foreach(int rows in new[]{2,4,8,16})
  {
   var watch=System.Diagnostics.Stopwatch.StartNew();
   var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(160,50,PolynomialDistanceMethod:PolynomialDistanceMethod.FastDelta),rowsPerDispatch:rows);
   if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid Newton tile probe.");
   Console.WriteLine($"Newton tiles {device.Name}, rows={rows}, hits={frame.HitCount}, ms={watch.Elapsed.TotalMilliseconds:0}");
  }
 }
 return;
}
if(args.Contains("--newton-bootstrap"))
{
 var recipe=Recipes.NewtonPow3();
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=64,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
 const int width=480,height=270;
 var camera=RayCamera.LookAt(new(2.75,-3.85,2.2),new(0,0,0),width,height);
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  var watch=System.Diagnostics.Stopwatch.StartNew();
  using var gpu=new OpenClMandelbulb(device);
  double init=watch.Elapsed.TotalMilliseconds;watch.Restart();
  var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(96,50,PolynomialDistanceMethod:PolynomialDistanceMethod.FastDelta),rowsPerDispatch:16);
  if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid Newton bootstrap frame.");
  Console.WriteLine($"Newton bootstrap {device.Name}, binaryCache={gpu.ProgramCacheHit}, initMs={init:0}, renderMs={watch.Elapsed.TotalMilliseconds:0}, hits={frame.HitCount}");
 }
 return;
}
if(args.Contains("--newton-method-tiles"))
{
 var recipe=Recipes.NewtonPow3();
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=96,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color));
 const int width=768,height=432;
 var camera=RayCamera.LookAt(new(2.75,-3.85,2.2),new(0,0,0),width,height);
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  var masks=new Dictionary<PolynomialDistanceMethod,bool[]>();
  foreach(var method in new[]{PolynomialDistanceMethod.OfficialAnalytic,PolynomialDistanceMethod.FastDelta,PolynomialDistanceMethod.OfficialDelta})
  {
   var watch=System.Diagnostics.Stopwatch.StartNew();
   var frame=gpu.RenderField(field,camera,width,height,new PreviewQuality(160,50,PolynomialDistanceMethod:method),rowsPerDispatch:16);
   if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid Newton method/tile probe.");
   masks[method]=Enumerable.Range(0,width*height).Select(i=>frame.Pixels[i*8+3]>0).ToArray();
   Console.WriteLine($"Newton method {device.Name}, {method}, hits={frame.HitCount}, ms={watch.Elapsed.TotalMilliseconds:0}");
  }
  foreach(var method in new[]{PolynomialDistanceMethod.OfficialAnalytic,PolynomialDistanceMethod.FastDelta})
  {
   int changed=Enumerable.Range(0,width*height).Count(i=>masks[method][i]!=masks[PolynomialDistanceMethod.OfficialDelta][i]);
   Console.WriteLine($"Newton mask difference {device.Name}, {method} vs official six-sample: {changed} pixels");
  }
 }
 return;
}
if(args.Contains("--newton-delta"))
{
 var recipe=Recipes.NewtonPow3();
 var profile=FieldMarchProfile.ForProgram(recipe.Program);
 if(profile.PolynomialDistanceMethod!=PolynomialDistanceMethod.OfficialDelta)throw new Exception("Newton Pow3 did not select official delta DE.");
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=250,Bailout=recipe.Bailout,AddConstant=false},recipe.Distance,recipe.Color,MarchDefaults:profile));
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices())
 {
  using var gpu=new OpenClMandelbulb(device);
  foreach(var zoom in new[]{1.0,0.55,0.25})
  {
   const int width=160,height=120;
   var camera=RayCamera.LookAt(new(5*zoom,-7*zoom,4*zoom),new(0,0,0),width,height);
   foreach(var method in new[]{PolynomialDistanceMethod.OfficialAnalytic,PolynomialDistanceMethod.OfficialDelta,PolynomialDistanceMethod.FastDelta})
   {
    var watch=System.Diagnostics.Stopwatch.StartNew();
    var quality=profile.Resolve(50) with{PolynomialDistanceMethod=method};
   var frame=gpu.RenderField(field,camera,width,height,quality);
   if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception($"Newton render failed on {device.Name}, {method}, zoom {zoom}");
   if(device.Name.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase))
   {
    Directory.CreateDirectory("artifacts/newton-delta");
    using var bitmap=new System.Drawing.Bitmap(width,height);
    for(int y=0;y<height;y++)for(int x=0;x<width;x++)bitmap.SetPixel(x,y,frame.Pixels[(y*width+x)*8+3]>0?System.Drawing.Color.Black:System.Drawing.Color.White);
    bitmap.Save($"artifacts/newton-delta/zoom-{zoom}-{method}.png",System.Drawing.Imaging.ImageFormat.Png);
   }
    Console.WriteLine($"Newton Pow3 {device.Name}, zoom={zoom}, method={method}, hits={frame.HitCount}, ms={watch.Elapsed.TotalMilliseconds:0}");
   }
  }
 }
 return;
}
if(args.Contains("--p3-de"))
{
 Directory.CreateDirectory("artifacts/p3-de");
 var devicesP3=OpenClMandelbulb.EnumerateGpuDevices();if(devicesP3.Count==0)throw new Exception("No GPU");
 using var gpuP3=new OpenClMandelbulb(devicesP3[0]);
 var eye=new Vector4d(8.19096164071279,10.239935218553558,8.382001941152062);
 var target=eye+new Vector4d(-0.5680735863625961,-0.6355243990937711,-0.5228777473115866);
 var cameraP3=RayCamera.LookAt(eye,target,160,90);
 foreach(var kind in new[]{PlaneBulbKind.Mandelbulb2,PlaneBulbKind.Mandelbulb3})
 {
  var recipe=Recipes.MandelbulbPlane2(kind);var it=new IterationSettings{MaximumIterations=250,Bailout=10,AddConstant=false};
  var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,it,recipe.Distance,recipe.Color));
  var masks=new List<bool[]>();
  foreach(double de in new[]{1.0,kind==PlaneBulbKind.Mandelbulb2?0.194984:0.158489})
  {
   var frame=gpuP3.RenderField(field,cameraP3,160,90,new PreviewQuality(1024,50,1,de));
   var mask=Enumerable.Range(0,160*90).Select(i=>frame.Pixels[i*8+3]>0).ToArray();masks.Add(mask);
   using var bitmap=new System.Drawing.Bitmap(160,90);
   for(int y=0;y<90;y++)for(int x=0;x<160;x++)bitmap.SetPixel(x,y,mask[y*160+x]?System.Drawing.Color.White:System.Drawing.Color.Black);
   bitmap.Save($"artifacts/p3-de/{kind}-{de:0.######}.png",System.Drawing.Imaging.ImageFormat.Png);
   Console.WriteLine($"P3 {kind} DE={de}: hits {mask.Count(x=>x)}");
  }
  int onlyDefault=Enumerable.Range(0,160*90).Count(i=>masks[0][i]&&!masks[1][i]);
  int onlyOfficial=Enumerable.Range(0,160*90).Count(i=>!masks[0][i]&&masks[1][i]);
  Console.WriteLine($"P3 {kind}: only default={onlyDefault}, only official-example={onlyOfficial}");
 }
 return;
}
var records=new List<object>();var devices=OpenClMandelbulb.EnumerateGpuDevices();if(devices.Count==0)throw new Exception("No GPU; no CPU fallback.");
foreach(var device in devices)foreach(var recipe in new[]{Recipes.Xenodreambuie(),Recipes.Aexion()})
{
 using var gpu=new OpenClMandelbulb(device);var iteration=new IterationSettings{MaximumIterations=250,Bailout=recipe.Bailout,AddConstant=false};var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,iteration,recipe.Distance,recipe.Color,MarchDefaults:FieldMarchProfile.ForProgram(recipe.Program)));
 foreach(double zoom in new[]{0.55,1.0,1.8})
 {
  var eye=new Vector4d(5*zoom,-7*zoom,4*zoom);var camera=RayCamera.LookAt(eye,new(0,0,0),160,90);var profile=FieldMarchProfile.ForProgram(recipe.Program);var frame=gpu.RenderField(field,camera,160,90,profile.Resolve(50));var analytic=gpu.RenderField(field,camera,160,90,new PreviewQuality(512,50,1,1));
  if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x))||analytic.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception($"Formula-specific zoom render invalid: {recipe.Name}, zoom={zoom}, GPU={device.Name}");
  int recovered=Enumerable.Range(0,160*90).Count(i=>frame.Pixels[i*8+3]>0&&analytic.Pixels[i*8+3]<=0);int lost=Enumerable.Range(0,160*90).Count(i=>frame.Pixels[i*8+3]<=0&&analytic.Pixels[i*8+3]>0);
  Console.WriteLine($"PASS zoom probe {recipe.Name} on {device.Name}, zoom={zoom}, hits {analytic.HitCount}->{frame.HitCount}, recovered={recovered}, changed opposite={lost}");
 }
}
var recipes=new[]{Recipes.Mandelbox(),Recipes.MandelboxFast(),Recipes.Menger(),Recipes.Sierpinski(),Recipes.Mandelbulb(),Recipes.Sierpinski4D(),Recipes.Quaternion3D(),Recipes.Quaternion4D(),Recipes.QuaternionCubic4D(),Recipes.HypercomplexV2(),Recipes.SierpinskiV2(),Recipes.SierpinskiV3(),Recipes.SierpinskiV4(),Recipes.MandelbulbAbs(),Recipes.MandelbulbPlane2(),Recipes.MandelbulbPlane2(PlaneBulbKind.Mandelbulb3)};
foreach(var device in devices)foreach(var recipe in recipes){
 var it=new IterationSettings{MaximumIterations=30,Bailout=recipe.Bailout,AddConstant=false};var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,it,recipe.Distance,recipe.Color));field.Validate();
 var json=JsonSerializer.Serialize(field);var copy=JsonSerializer.Deserialize<FieldGraph>(json)!;copy.Validate();if(copy.Root is not OrbitProgramFieldNode op||op.Program.Steps.Count!=recipe.Program.Steps.Count)throw new Exception("Field JSON failed");
 // Fresh device engine -> direct RenderField, without preparing/probing the Field first.
 using var gpu=new OpenClMandelbulb(device);var camera=RayCamera.LookAt(new(5,-7,4),new(0,0,0),40,30);var frame=gpu.RenderField(field,camera,40,30);
 if(frame.HitCount==0||frame.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Direct orbit render failed: "+recipe.Name);
 var points=new Vector4d[]{new(.3,.2,.1),new(2,1,.5),new(-1.4,.7,.2),new(.5,0,0)};var samples=gpu.EvaluateFieldGraph(points,field);if(samples.Any(x=>!double.IsFinite(x.Distance)))throw new Exception("Nonfinite Field");
 // Compare the composed orbit with the existing 0.1.86 formula path, not just nonempty images.
 bool hasLegacy=!recipe.Name.StartsWith("Sierpinski3D V",StringComparison.Ordinal)&&recipe.Name is not ("Mandelbulb Abs" or "Mandelbulb 2 and 3");
 FieldNode legacy=recipe.Name switch{
  "Quaternion3D"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.Quaternion3D,1),it with{AddConstant=true}),
  "Quaternion4D"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.Quaternion4D,1),it with{AddConstant=true}),
  "QuaternionCubic4D"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.QuaternionCubic4D,1),it with{AddConstant=true}),
  "HypercomplexV2"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.HypercomplexV2,1),it with{AddConstant=true}),
  "Mandelbox"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.Mandelbox,2),it with{AddConstant=true}),
  "Mandelbox Fast"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.MandelboxFast,2),it with{AddConstant=true}),
  "Menger"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.MengerSponge,3),it),
  "Sierpinski4D"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.Sierpinski4D,2,Offset:new(1,1,1,1),OffsetStart:0,OffsetStop:250),it),
  "Sierpinski3D"=>new OfficialFormulaFieldNode(new(OfficialFormulaKind.Sierpinski3D,2,Offset:new(1,1,1)),it),
  _=>new MandelbulbFieldNode(new(8),it with{AddConstant=true})};
 var expected=hasLegacy?gpu.EvaluateFieldGraph(points,new(legacy)):Array.Empty<FieldSample>();
 for(int q=0;hasLegacy&&q<samples.Length;q++)if(Math.Abs(samples[q].Distance-expected[q].Distance)>0.002*Math.Max(1,Math.Abs(expected[q].Distance)))throw new Exception($"Composed/legacy DE differs: {recipe.Name}, q={q}, generated={samples[q]}, legacy={expected[q]}");
 var legacyFrame=hasLegacy?gpu.RenderField(new(legacy),camera,40,30):null;int maskMismatch=hasLegacy?Enumerable.Range(0,1200).Count(n=>(frame.Pixels[n*8+3]>0)!=(legacyFrame!.Pixels[n*8+3]>0)):-1;if(hasLegacy&&maskMismatch>60)throw new Exception("Composed/legacy hit masks differ: "+recipe.Name);
 var colored=gpu.RenderField(field,camera,40,30,coloring:new ColoringControls(enabled:true));if(colored.Pixels.Any(x=>!float.IsFinite(x)))throw new Exception("Invalid gradient render: "+recipe.Name);int chromatic=Enumerable.Range(0,1200).Count(n=>colored.Pixels[n*8+3]>0&&Math.Max(Math.Abs(colored.Pixels[n*8]-colored.Pixels[n*8+1]),Math.Abs(colored.Pixels[n*8+1]-colored.Pixels[n*8+2]))>.01);if(chromatic==0)throw new Exception("Gradient not connected: "+recipe.Name);
 var normals=gpu.EvaluateFieldNormals([new(2,1,.5)],field,.001);if(normals.Any(x=>!x.IsFinite))throw new Exception("Invalid payload offset in normal probe");
 var boolean=FieldGraphComposer.Boolean(field,new(new PrimitiveFieldNode(new ScenePrimitive{Enabled=true,Kind=PrimitiveKind.Sphere,Center=new(0,0,0),Dimensions=new(1,1,1)})),CsgOperation.Subtraction);
 gpu.EvaluateFieldGraph(points,boolean);
 var handle=typeof(OpenClMandelbulb).GetField("program",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;var before=(IntPtr)handle.GetValue(gpu)!;
 var changed=new FieldGraph(new OrbitProgramFieldNode(recipe.Program.Append(new TranslateStep(new(.125,.07,-.03))),it,recipe.Distance,recipe.Color));gpu.EvaluateFieldGraph(points,changed);if((IntPtr)handle.GetValue(gpu)! !=before)throw new Exception("Orbit edits rebuilt the kernel.");
 records.Add(new{device=device.Name,recipe=recipe.Name,hits=frame.HitCount,pixels=40*30,coldRender=true,fieldProbe=true,normalProbe=true,booleanProbe=true,legacyDistanceParity=hasLegacy,editsKeepCompiledKernel=true,legacyMaskMismatches=maskMismatch,gradientChromaticPixels=chromatic});Console.WriteLine($"PASS {device.Name}: {recipe.Name}, hits {frame.HitCount}");
}
File.WriteAllText("artifacts/field-validation.json",JsonSerializer.Serialize(new{cases=records,viewportAccepted=false,clusterHostAccepted=false},new JsonSerializerOptions{WriteIndented=true}));
