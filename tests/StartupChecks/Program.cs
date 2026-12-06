// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Text.Json;
using Mandelhopper.Core;
using Mandelhopper.Orbit;
using Mandelhopper.Backends.OpenCl;
if(args.Contains("--progress")) {
 foreach(var device in OpenClMandelbulb.EnumerateGpuDevices()) {
  var phases=new List<string>();using var gpu=new OpenClMandelbulb(device,phase=>{phases.Add(phase);Console.WriteLine(device.Name+": "+phase);});
  if(!phases.Contains("binary cache lookup")||!phases.Contains("GPU kernels / buffers")||!phases.Any(s=>s.Contains("binary cache build")||s.Contains("source build")))throw new Exception("OpenCL progress missed its program build stage.");
  Console.WriteLine($"PASS GPU progress {device.Name}: {string.Join(" -> ",phases)}");
 }
 return;
}
if(args.Contains("--polynomial")){
 var polynomialRecords=new List<object>();foreach(var device in OpenClMandelbulb.EnumerateGpuDevices()){
 using var gpu=new OpenClMandelbulb(device);var recipe=Recipes.HypercomplexV2();var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=96,AddConstant=false,Bailout=10},recipe.Distance,recipe.Color));var camera=RayCamera.LookAt(new(5,-7,4),new(0,0,0),320,240);
 foreach(var method in new[]{PolynomialDistanceMethod.OfficialAnalytic,PolynomialDistanceMethod.OrbitJacobian}){
 var polynomialTimer=Stopwatch.StartNew();var frame=gpu.RenderField(field,camera,320,240,quality:new PreviewQuality(160,100,PolynomialDistanceMethod:method),rowsPerDispatch:2);var row=new{device=device.Name,method=method.ToString(),milliseconds=polynomialTimer.Elapsed.TotalMilliseconds,frame.HitCount};polynomialRecords.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
 }
 }
 Directory.CreateDirectory("artifacts");File.WriteAllText("artifacts/polynomial-performance.json",JsonSerializer.Serialize(polynomialRecords,new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Contains("--viewport")){
 var viewportDevices=OpenClMandelbulb.EnumerateGpuDevices();var viewportRecords=new List<object>();
 foreach(var d in viewportDevices){
 var viewportTimer=Stopwatch.StartNew();using var gpu=new OpenClMandelbulb(d);double initializeMs=viewportTimer.Elapsed.TotalMilliseconds;
 var recipe=Recipes.Mandelbulb();
 foreach(var size in new[]{(width:768,height:432,iterations:96,steps:160),(width:1280,height:720,iterations:250,steps:512)}){
 var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=size.iterations,AddConstant=false,Bailout=10},recipe.Distance,recipe.Color));var camera=RayCamera.LookAt(new(5,-7,4),new(0,0,0),size.width,size.height);
 for(int pass=0;pass<2;pass++){
 viewportTimer.Restart();var frame=gpu.RenderField(field,camera,size.width,size.height,quality:new PreviewQuality(size.steps,100),rowsPerDispatch:2);double renderMs=viewportTimer.Elapsed.TotalMilliseconds;
 if(frame.HitCount==0)throw new Exception("Blank viewport render.");
 var row=new{device=d.Name,initializeMs,size.width,size.height,size.iterations,pass,renderMs,frame.HitCount};viewportRecords.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
 }
 }
 }
 Directory.CreateDirectory("artifacts");File.WriteAllText("artifacts/startup-viewport.json",JsonSerializer.Serialize(viewportRecords,new JsonSerializerOptions{WriteIndented=true}));return;
}
var timer=Stopwatch.StartNew();var devices=OpenClMandelbulb.EnumerateGpuDevices().Where(d=>!args.Contains("--nvidia-only")||d.Vendor.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase)).ToArray();double enumerationMs=timer.Elapsed.TotalMilliseconds;
if(devices.Length==0)throw new Exception("No GPU.");var records=new List<object>();
bool verifyJitReuse=args.Contains("--verify-jit-reuse");
if(verifyJitReuse&&!devices.Any(d=>d.Vendor.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase)))throw new Exception("NVIDIA JIT reuse check requires an NVIDIA GPU.");
foreach(var d in devices)for(int pass=0;pass<2;pass++){
 timer.Restart();bool boxOnly=args.Contains("--box-program");bool kleinianOnly=args.Contains("--kleinian4d-program");bool aboxOnly=args.Contains("--abox-program");int aboxLayout=int.Parse(args.FirstOrDefault(a=>a.StartsWith("--abox-layout="))?.Substring(14)??"-1");using var gpu=new OpenClMandelbulb(d,null,boxOnly,kleinianOnly,aboxOnly,aboxLayout);double initializeMs=timer.Elapsed.TotalMilliseconds;
 var recipe=aboxOnly?(aboxLayout switch{1=>Recipes.AboxMod13(),2=>Recipes.AboxMod12(),3=>Recipes.AboxMod14(),4=>Recipes.AboxMod15(),5=>Recipes.AboxTetra4D(),6=>Recipes.MandelboxVariable(),7=>Recipes.AmazingSurfM3D(),8=>Recipes.MandelnestFull(),9=>Recipes.Aexion4DV2(),10=>Recipes.BenesiPineTree(),11=>Recipes.BenesiT1PineTree(),12=>Recipes.MandelbarV2(),13=>Recipes.SphereTreeV4(),14=>Recipes.SphereTreeV5(),15=>Recipes.AexionOctopusMod(),16=>Recipes.MandelboxMenger(),17=>Recipes.BoxFoldBulbMenger(),18=>Recipes.MandelbulbQuaternion(),19=>Recipes.AboxKlein(),20=>Recipes.AmazingSurfKlein(),>=21 and <=43=>Recipes.Hybrid(aboxLayout+130).Recipe,_=>Recipes.AboxMod11()}):kleinianOnly?Recipes.PseudoKleinian4D():boxOnly?Recipes.Abox4D():Recipes.Mandelbulb();var field=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=aboxLayout>=15?250:aboxLayout>=13?1:30,AddConstant=false,Bailout=recipe.Bailout},recipe.Distance,recipe.Color));if(aboxOnly&&aboxLayout>=31){var orbit=(OrbitProgramFieldNode)field.Root;field=field with{Root=orbit with{MarchDefaults=FieldMarchProfile.ForProgram(recipe.Program)}};}var camera=RayCamera.LookAt(new(5,-7,4),new(0,0,0),48,36);
 timer.Restart();var a=gpu.RenderField(field,camera,48,36,quality:aboxOnly&&aboxLayout>=31?FieldMarchProfile.ForField(field).Resolve(100):null,rowsPerDispatch:2);double firstRenderMs=timer.Elapsed.TotalMilliseconds;
 timer.Restart();var b=gpu.RenderField(field,camera,48,36,quality:aboxOnly&&aboxLayout>=31?FieldMarchProfile.ForField(field).Resolve(100):null,rowsPerDispatch:2);double nextRenderMs=timer.Elapsed.TotalMilliseconds;
 if(a.HitCount==0||!a.Pixels.SequenceEqual(b.Pixels))throw new Exception($"Render mismatch: hits{a.HitCount}/{b.HitCount}, equal={a.Pixels.SequenceEqual(b.Pixels)}.");
 if(pass==1&&!gpu.ProgramCacheHit)throw new Exception($"OpenCL binary cache missed the second {d.Name} initialization.");
 if(verifyJitReuse&&d.Vendor.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase)){
 if(!gpu.ProgramCacheHit||gpu.ProgramBuildMilliseconds>=2000)throw new Exception("Warm NVIDIA program build exceeded 2 seconds or missed the PTX cache.");
 if(!Directory.Exists(gpu.DriverJitCachePath)||!Directory.EnumerateFiles(gpu.DriverJitCachePath,"*",SearchOption.AllDirectories).Any())throw new Exception("Driver JIT cache contains no files.");
}
var row=new{device=d.Name,pass,cacheHit=gpu.ProgramCacheHit,gpu.ProgramBinaryFormat,gpu.DriverJitCachePath,cacheMax=Environment.GetEnvironmentVariable("CUDA_CACHE_MAXSIZE"),gpu.ProgramBuildMilliseconds,gpu.ProgramWaitMilliseconds,boxOnly,kleinianOnly,aboxOnly,aboxLayout,initializeMs,firstRenderMs,nextRenderMs};records.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
}
Directory.CreateDirectory("artifacts");File.WriteAllText(args.Contains("--report")?args[Array.IndexOf(args,"--report")+1]:verifyJitReuse?"artifacts/startup-jit-reuse-0.2.31.json":"artifacts/startup-before.json",JsonSerializer.Serialize(new{enumerationMs,records},new JsonSerializerOptions{WriteIndented=true}));
