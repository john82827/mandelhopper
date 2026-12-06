// SPDX-License-Identifier: GPL-3.0-or-later
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;

static class Program
{
 [STAThread]static void Main(string[] args)
 {
  string package=Path.GetFullPath(args[0]),install="C:/Program Files/Rhino 8/System";
  Environment.SetEnvironmentVariable("PATH",install+Path.PathSeparator+Environment.GetEnvironmentVariable("PATH"));
  AppDomain.CurrentDomain.AssemblyResolve+=(_,eventArgs)=>{string name=new AssemblyName(eventArgs.Name).Name!;string filename=name+".dll";foreach(var folder in new[]{package,install+"/netcore",install,"C:/Program Files/Rhino 8/Plug-ins/Grasshopper"}){var file=Path.Combine(folder,filename);if(File.Exists(file))return Assembly.LoadFrom(file);}return null;};
  Run(package,args.Contains("--hybrid95-scoped"),args.Contains("--ports96"),args.Contains("--image97"),args.Contains("--image99"),args.Contains("--transform100"),args.Contains("--mod1-shell101"));
 }
 [MethodImpl(MethodImplOptions.NoInlining)]static void Run(string package,bool scoped,bool ports96,bool image97,bool image99,bool transform100,bool mod1Shell101)
 {
  var packageLibraries=new[]{"Mandelhopper.Orbit.Grasshopper.gha","Mandelhopper.Grasshopper.gha"}.Select(name=>Assembly.LoadFrom(Path.Combine(package,name))).ToArray();
  using var host=new Rhino.Runtime.InProcess.RhinoCore(["/nosplash","/notemplate"],Rhino.Runtime.InProcess.WindowStyle.NoWindow);
  var server=new GH_ComponentServer();typeof(Instances).GetField("m_comServer",BindingFlags.Static|BindingFlags.NonPublic)!.SetValue(null,server);var parse=server.GetType().GetMethod("ParseGHA",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,[typeof(Assembly),typeof(string),typeof(GH_LoadingMechanism)],null)!;
  foreach(var assembly in new[]{typeof(GH_Cluster).Assembly}.Concat(packageLibraries)){var path=assembly.Location;if(parse.Invoke(server,[assembly,path,GH_LoadingMechanism.Direct]) is null)throw new Exception("Package library registration failed.");}
  string[] customHybridNames=["Mandelbulb + Menger","Mandelbox + Sierpinski3D","Quaternion3D + Menger","Amazing Surf + Menger","Mandelbulb + Amazing Surf"];
  string[] hybridNames=["Mandelbox + Menger","Box Fold Bulb Menger","Mandelbulb + Quaternion","ABox + Klein","Amazing Surf + Klein",..customHybridNames,"Mandelbox + Mandelbulb Power2","Mandelbulb Power2 + Kaleidoscopic IFS","Mandelbox + Box Fold Bulb Pow2","Quaternion + Menger (Official)","Mandelbox + Menger + Mandelbulb Power2","ABox Surf Box","Amazing Surf + Klein V2","Benesi Pwr2 Mandelbulb","Box Fold 4D Bulb Pow2","Box Fold Bulb Pow2","Box Fold Bulb Pow2 V2","Box Fold Bulb Pow2 V3","Box Fold Quaternion","Box Fold Bulb V4"];
  string[] transformNames=["Menger + Abs Add Conditional","Menger 4D + Abs Add Multi 4D","Menger Mod1 + Add Constant Mod1","Menger Cross KIFS + Diagonal Fold"];
  HashSet<string>? selection=mod1Shell101?new(["Menger Mod1 + Add Constant Mod1"]):transform100?new(transformNames):image99?new(["Box Fold Bulb Pow2 V2","Box Fold Bulb Pow2 V3","Box Fold Quaternion","Box Fold Bulb V4"]):image97?new(["ABox Surf Box","Amazing Surf + Klein V2","Benesi Pwr2 Mandelbulb","Box Fold 4D Bulb Pow2","Box Fold Bulb Pow2"]):ports96?JsonDocument.Parse(File.ReadAllText("artifacts/ports96/plan.json")).RootElement.EnumerateArray().Select(r=>r.GetProperty("name").GetString()!).ToHashSet():scoped?new(["Mandelbox + Box Fold Bulb Pow2","Quaternion + Menger (Official)"]):null;
  var document=new GH_Document{Enabled=true};var objects=new List<GH_Cluster>();
  foreach(var path in Directory.GetFiles(Path.Combine(package,"UserObjects"),"*.ghuser").Order()) {if(selection is not null&&!selection.Contains(Path.GetFileNameWithoutExtension(path)))continue;var user=new GH_UserObject(path);user.ReadFromFile();if(user.Description.SubCategory!=(transformNames.Contains(Path.GetFileNameWithoutExtension(path))?"03 Fractal + Transform":hybridNames.Contains(Path.GetFileNameWithoutExtension(path))?"03 Hybrid Clusters":((new[]{"Aexion Octopus Mod","Benesi Mag Transforms","SphereTree V2","SphereTree V4","SphereTree V5","Mandelnest Full","Aexion 4D V2","Benesi Pine Tree","Benesi T1 Pine Tree","Mandelbar V2","ABox Tetra 4D","Mandelbox Variable","Mandelbulb Kali Multi","Amazing Surf M3D","Mandelnest 4D","ABox Mod 11","ABox Mod 12","ABox Mod 13","ABox Mod 14","ABox Mod 15","Pseudo Kleinian Mod 2","Pseudo Kleinian Mod 3","Pseudo Kleinian Mod 5","Pseudo Kleinian Mod 6","Pseudo Kleinian 4D","Mandalay Box V2","Mandalay KIFS","Pseudo Kleinian Mod 1","Pseudo Kleinian Mod 4","Pseudo Kleinian Mod 7","JosLeys-Kleinian V3","JosLeys-Kleinian V4","Pseudo Kleinian stdDE","JosLeys-Kleinian V2","Bristorbrot V2","Bristorbrot 4D","Xenodreambuie V2","Xenodreambuie V3","Mandelnest V2","Amazing Surf Mod 1","Amazing Surf Mod 2","Amazing Surf Mod 3","Amazing Surf Mod 4","Amazing Surf Multi","ABox Mod Kali","ABox Mod Kali V2","ABox Mod Kali V3","ABox Mod Kali Eiffie","ABox VS icen1","Mandelbox Fast","ABox Mod 1","ABox Mod 2","ABox Smooth","ABox Sphere 4D","ABox Tetra","ABox 4D","Mandelbox Vary Scale 4D","Mandelbox Smooth","ABox Donut 4D","ABox Donut 4D V2"}.Contains(Path.GetFileNameWithoutExtension(path))||Path.GetFileNameWithoutExtension(path).StartsWith("Sierpinski3D V",StringComparison.Ordinal)||Path.GetFileNameWithoutExtension(path).StartsWith("Mandelbulb ",StringComparison.Ordinal)||Path.GetFileNameWithoutExtension(path).StartsWith("Menger",StringComparison.Ordinal)&&Path.GetFileNameWithoutExtension(path)!="Menger Sponge")?"03 Variant Clusters":"03 Fractal Clusters")))throw new Exception("Wrong User Object category: "+Path.GetFileName(path)+" / "+user.Description.SubCategory);if(user.InstantiateObject() is not GH_Cluster cluster)throw new Exception("Package User Object did not instantiate.");document.AddObject(cluster,false);objects.Add(cluster);}
  document.NewSolution(true);var results=new List<object>();
  foreach(var cluster in objects){var data=cluster.Params.Output[0].VolatileData.AllData(true).Single();if(data.GetType().FullName is not ("Mandelhopper.Grasshopper.FieldGoo"))throw new Exception("Wrong Field type.");var origin=Path.GetFullPath(data.GetType().Assembly.Location);if(!origin.StartsWith(package+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Field loaded outside the package: "+origin);var field=data.GetType().GetProperty("Value")!.GetValue(data)!;if(cluster.Name=="ABox Mod Kali Eiffie"){var root=field.GetType().GetProperty("Root")!.GetValue(field)!;if(root.GetType().GetProperty("Color")!.GetValue(root)!.ToString()!="ABoxEscape")throw new Exception("Packaged Eiffie lost formula-bailout color profile.");}if(new[]{"Mandelbulb Power2","Mandelbulb Pow2 V1","Mandelbulb Pow2 V2","Mandelbulb Atan2 Power2"}.Contains(cluster.Name)){
    var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;
    if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)!!=.25||defaults.GetType().GetProperty("PolynomialDistanceMethod")!.GetValue(defaults)!.ToString()!="OfficialAnalytic")throw new Exception("Packaged quadratic Cluster lost its march profile: "+cluster.Name);
  }if(cluster.Name=="Mandelbulb Kali Multi"){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;
   if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)!!=.18197)throw new Exception("Kali icon march factor missing");
   var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   var first=steps.Single(x=>x.GetType().Name=="PolarFirstStageStep");var second=steps.Single(x=>x.GetType().Name=="PolarSecondStageStep");var abs=steps.Single(x=>x.GetType().Name=="AbsoluteStep");
   if((int)first.GetType().GetProperty("Order")!.GetValue(first)!!=4||(int)second.GetType().GetProperty("Order")!.GetValue(second)!!=5||!(bool)abs.GetType().GetProperty("Z")!.GetValue(abs)!||Math.Abs((double)second.GetType().GetProperty("Beta")!.GetValue(second)!+33.71*Math.PI/180)>5e-9)throw new Exception("Kali icon preset parameters missing: "+JsonSerializer.Serialize(new { firstOrder=first.GetType().GetProperty("Order")!.GetValue(first), secondOrder=second.GetType().GetProperty("Order")!.GetValue(second), absZ=abs.GetType().GetProperty("Z")!.GetValue(abs), beta=second.GetType().GetProperty("Beta")!.GetValue(second) }));
  }if(new[]{"Mandelbulb Tails","Mandelbulb Tails V2"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;
   if(defaults.GetType().GetProperty("PolynomialDistanceMethod")!.GetValue(defaults)!.ToString()!="OfficialDelta")throw new Exception("Packaged Tails Cluster lost Delta profile.");
  }if(cluster.Name=="Mandelbulb Abs Power2"){
    var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;
    if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)!!=.03125||(int)defaults.GetType().GetProperty("Steps")!.GetValue(defaults)!!=4096)throw new Exception("Abs Power2 lost refined profile.");
  }if(cluster.Name=="Mandelbulb Eye" && !cluster.Params.Input.Single(p=>p.NickName=="TF").Description.Contains("Preset default: 1."))throw new Exception("Eye lost raw formula default.");
  if(new[]{"Mandelnest Full","Aexion 4D V2","Benesi Pine Tree","Benesi T1 Pine Tree","Mandelbar V2"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;
   var iteration=root.GetType().GetProperty("Iteration")!.GetValue(root)!;
   if((int)iteration.GetType().GetProperty("MaximumIterations")!.GetValue(iteration)! != (cluster.Name=="Mandelnest Full"?28:250))throw new Exception("New packaged iteration preset changed: "+cluster.Name);
   if((double)iteration.GetType().GetProperty("Bailout")!.GetValue(iteration)! != (cluster.Name=="Aexion 4D V2"?10000:10))throw new Exception("New packaged bailout changed: "+cluster.Name);
   if(root.GetType().GetProperty("Distance")!.GetValue(root)!.ToString()!="Logarithmic")throw new Exception("New packaged distance profile changed: "+cluster.Name);
  }
  if(new[]{"Aexion Octopus Mod","Benesi Mag Transforms","SphereTree V2","SphereTree V4","SphereTree V5"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var iteration=root.GetType().GetProperty("Iteration")!.GetValue(root)!;
   bool tree=cluster.Name.StartsWith("SphereTree");string distance=cluster.Name=="Aexion Octopus Mod"?"Logarithmic":cluster.Name is "SphereTree V2" or "SphereTree V5"?"Custom":"Linear";
   if((int)iteration.GetType().GetProperty("MaximumIterations")!.GetValue(iteration)! !=(tree?1:250)||(double)iteration.GetType().GetProperty("Bailout")!.GetValue(iteration)! !=(tree?100:10)||root.GetType().GetProperty("Distance")!.GetValue(root)!.ToString()!=distance)throw new Exception("Tree batch packaged preset changed: "+cluster.Name);
  }
  if(cluster.Name=="Aexion Octopus Mod"){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();var map=steps.Single(s=>s.GetType().Name=="OctopusMapStep");var scale=map.GetType().GetProperty("Scale")!.GetValue(map)!;
   foreach(string axis in new[]{"X","Y","Z"})if((double)scale.GetType().GetProperty(axis)!.GetValue(scale)! !=1)throw new Exception("Octopus raw preset scale missing");
   var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;if(defaults.GetType().GetProperty("PolynomialDistanceMethod")!.GetValue(defaults)!.ToString()!="OfficialDelta")throw new Exception("Octopus lost official Delta profile");
  }
  if(cluster.Name is "Amazing Surf Mod 1" or "Amazing Surf Multi"){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;
   var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   var fold=steps.First(x=>x.GetType().Name=="PlanarFoldStep");var sphere=steps.Single(x=>x.GetType().Name=="MetricSphereFoldStep");
   if((int)fold.GetType().GetProperty("ColorRule")!.GetValue(fold)!!=(cluster.Name=="Amazing Surf Multi"?2:1)||(double)sphere.GetType().GetProperty("InnerColor")!.GetValue(sphere)!!=.2)throw new Exception("Packaged Surf lost event coloring.");
   if(cluster.Name=="Amazing Surf Multi"&&steps[0].GetType().Name!="OrbitCaptureStep")throw new Exception("Packaged Multi lost entry snapshot.");
  }
  if(new[]{"Bristorbrot V2","Bristorbrot 4D","Xenodreambuie V2","Xenodreambuie V3","Mandelnest V2"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   string expectedType=cluster.Name.StartsWith("Bristorbrot")?"BristorProductStep":cluster.Name.StartsWith("Xenodreambuie")?"FoldedPolarPowerStep":"AxisTrigPowerStep";var map=steps.Single(x=>x.GetType().Name==expectedType);
   if(expectedType=="BristorProductStep"&&(bool)map.GetType().GetProperty("FourD")!.GetValue(map)! != (cluster.Name=="Bristorbrot 4D"))throw new Exception("Packaged Bristorbrot dimension changed.");
   if(expectedType=="FoldedPolarPowerStep"&&(int)map.GetType().GetProperty("PhaseMode")!.GetValue(map)! != (cluster.Name=="Xenodreambuie V2"?1:0))throw new Exception("Packaged Xenodreambuie phase changed.");
   if(expectedType!="BristorProductStep"&&(double)map.GetType().GetProperty("Power")!.GetValue(map)! !=9)throw new Exception("Packaged trig power changed.");
   var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)! !=.5)throw new Exception("Packaged algebra variant lost family safety factor.");
  }
  if(new[]{"Mandelbulb Bermarte","Mandelbulb Modulus","Mandelbulb Multi","Mandelbulb Multi2","Mandelbulb Sin Cos V4"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   if(steps.Count(x=>x.GetType().Name=="PolarCoordinateStep")!=(cluster.Name=="Mandelbulb Bermarte"?2:1))throw new Exception("Packaged polar recipe lost elementary steps.");
   if(cluster.Name=="Mandelbulb Modulus"&&!steps.Any(x=>x.GetType().Name=="AxisRemainderStep"))throw new Exception("Packaged Modulus lost signed remainder.");
   var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)! !=.5)throw new Exception("Packaged polar recipe lost local March safety factor.");
  }
  if(new[]{"Mandelbulb Kosalos","Mandelbulb Kosalos V2","Mandelbulb Lambda","Mandelbulb Pupuku","Mandelbulb Quadrat"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   string required=cluster.Name.Contains("Kosalos")?"PreviousLatitudeStep":cluster.Name.EndsWith("Lambda")?"TriplexProductStep":cluster.Name.EndsWith("Quadrat")?"TriplexSquareStep":"PolarCoordinateStep";
   if(!steps.Any(x=>x.GetType().Name==required))throw new Exception("Packaged feedback recipe lost elementary operation.");
   var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)! !=.5)throw new Exception("Packaged feedback recipe lost local safety profile.");
  }
  if(new[]{"Menger V6","Menger V7","Menger Cross KIFS","Menger Pwr2 Polynomial","JosLeys-Kleinian V2"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   string required=cluster.Name switch{"Menger V6"=>"PositiveDiagonalStep","Menger V7"=>"StrictNearestOffsetStep","Menger Cross KIFS"=>"IfsPlaneFoldStep","Menger Pwr2 Polynomial"=>"ComponentPolynomialStep",_=>"SineSeparationStep"};
   if(!steps.Any(x=>x.GetType().Name==required))throw new Exception("New variant lost elementary operation: "+cluster.Name);
   if(cluster.Name is "Menger V6" or "Menger V7"){
    if(root.GetType().GetProperty("Color")!.GetValue(root)!.ToString()!="ABoxEscape"||!steps.Any(x=>x.GetType().Name=="FoldConditionColorStep"))throw new Exception("Packaged Menger lost bounded event color.");
    if(cluster.Name=="Menger V7"){var color=steps.Single(x=>x.GetType().Name=="FoldConditionColorStep");if((int)color.GetType().GetProperty("Stop")!.GetValue(color)! !=4)throw new Exception("Menger V7 four-pass color preset lost.");}
    var iteration=root.GetType().GetProperty("Iteration")!.GetValue(root)!;
    if((int)iteration.GetType().GetProperty("MaximumIterations")!.GetValue(iteration)! !=1||root.GetType().GetProperty("Distance")!.GetValue(root)!.ToString()!="Custom")throw new Exception("Nested Menger preset lost iteration or distance profile.");
   }
  }
  if(cluster.Name=="JosLeys-Kleinian V2"){var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)! !=.125)throw new Exception("Jos V2 safety profile lost.");var iteration=root.GetType().GetProperty("Iteration")!.GetValue(root)!;if((double)iteration.GetType().GetProperty("Bailout")!.GetValue(iteration)! !=100000000)throw new Exception("Jos V2 cusp preset lost.");var backend=Assembly.LoadFrom(Path.Combine(package,"Mandelhopper.Backends.OpenCl.dll"));var pack=backend.GetType("Mandelhopper.Backends.OpenCl.OpenClMandelbulb")!.GetMethods(BindingFlags.NonPublic|BindingFlags.Static).Single(m=>m.Name=="PackFieldGraph"&&m.GetParameters().Length==1&&m.GetParameters()[0].ParameterType==field.GetType());var packed=(float[])pack.Invoke(null,[field])!;if(packed[6]!=20)throw new Exception("Packaged Jos V2 does not use the fused sequence.");}
  if(new[]{"ABox Mod 1","ABox Mod 2","ABox Smooth","ABox Tetra"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   if(root.GetType().GetProperty("Color")!.GetValue(root)!.ToString()!=(cluster.Name=="ABox Mod 1"?"Ifs":"ABoxEscape"))throw new Exception("Packaged ABox lost color profile.");
   if(cluster.Name=="ABox Smooth"){
    var color=steps.Single(x=>x.GetType().Name=="FoldDeltaColorStep");var window=color.GetType().GetProperty("Window")!.GetValue(color)!;
    if((int)window.GetType().GetProperty("Stop")!.GetValue(window)! !=6||(double)color.GetType().GetProperty("SphereWeight")!.GetValue(color)! !=.05||!cluster.Params.Input.Any(p=>p.NickName=="CI"))throw new Exception("Packaged Smooth lost clean color window.");
   }
   if(cluster.Name=="ABox Mod 1"&&(double)steps.Single(x=>x.GetType().Name=="MetricSphereScaleStep").GetType().GetProperty("Minimum")!.GetValue(steps.Single(x=>x.GetType().Name=="MetricSphereScaleStep"))! !=.1)throw new Exception("Packaged Mod 1 lost official example minimum radius.");
   if(cluster.Name=="ABox Tetra"){
    var iteration=root.GetType().GetProperty("Iteration")!.GetValue(root)!;if((int)iteration.GetType().GetProperty("MaximumIterations")!.GetValue(iteration)! !=83||!steps.Any(x=>x.GetType().Name=="RadiusColorStep"))throw new Exception("Packaged Tetra lost example iterations or color.");
   }
  }
  if(new[]{"Mandelbulb Juliabulb","Mandelbulb Plus Z","Mandelbulb Power 1234","Mandelbulb Sin Cos V2","Mandelbulb Sin Cos V3"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   string[] required=cluster.Name.EndsWith("Juliabulb")?["MagnitudeSortPairStep","AlignAxisSignStep","MetricComponentScaleStep"]:cluster.Name.EndsWith("Plus Z")?["PreviousOrbitConstantStep"]:cluster.Name.EndsWith("Power 1234")?["PolarPowerSumStep","PowerSumDerivativeStep"]:cluster.Name.EndsWith("V3")?["AngularRadiusStep","PolarBasisStep","SnapshotBlendStep"]:["PolarBasisStep","CachedCylinderStep"];
   if(required.Any(name=>!steps.Any(step=>step.GetType().Name==name)))throw new Exception("Packaged continuation recipe lost elementary operations.");
   var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;if((double)defaults.GetType().GetProperty("DeFactor")!.GetValue(defaults)! !=.5)throw new Exception("Packaged continuation recipe lost local safety profile.");
  }
  if(new[]{"Pseudo Kleinian Mod 2","Pseudo Kleinian Mod 3","Pseudo Kleinian Mod 5","Pseudo Kleinian Mod 6","Pseudo Kleinian 4D","Mandalay Box V2","Mandalay KIFS","Pseudo Kleinian Mod 1","Pseudo Kleinian Mod 4","Pseudo Kleinian Mod 7"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var program=root.GetType().GetProperty("Program")!.GetValue(root)!;var steps=((System.Collections.IEnumerable)program.GetType().GetProperty("Steps")!.GetValue(program)!).Cast<object>().ToArray();
   var iteration=root.GetType().GetProperty("Iteration")!.GetValue(root)!;
   object Step(string name)=>steps.Single(x=>x.GetType().Name==name);double Number(object x,string name)=>Convert.ToDouble(x.GetType().GetProperty(name)!.GetValue(x));
   if(cluster.Name=="Pseudo Kleinian Mod 2"){
    var offset=Step("TranslateStep").GetType().GetProperty("Offset")!.GetValue(Step("TranslateStep"))!;
    if(Number(offset,"X")!=0||Number(offset,"Y")!=0||Number(offset,"Z")!=0)throw new Exception("Packaged Mod2 retained partial Caves translation.");
   }
   if(cluster.Name=="Pseudo Kleinian Mod 5"){
    object Window(string type)=>Step(type).GetType().GetProperty("Window")!.GetValue(Step(type))!;
    if((bool)Window("LpNormScaleStep").GetType().GetProperty("Enabled")!.GetValue(Window("LpNormScaleStep"))!||(bool)Window("DiamondPlaneFoldStep").GetType().GetProperty("Enabled")!.GetValue(Window("DiamondPlaneFoldStep"))!||Number(Window("MinimumRadiusScaleStep"),"Stop")!=250||!cluster.Params.Input.Any(p=>p.Name=="Norm Stage Enabled")||!cluster.Params.Input.Any(p=>p.Name=="Diamond Stage Enabled"))throw new Exception("Packaged Mod5 lost editable stable branch.");
   }
   if(cluster.Name=="Pseudo Kleinian Mod 6"){
    var product=Step("ProductDistanceStep");if(!(bool)product.GetType().GetProperty("PlaneOnly")!.GetValue(product)!||Number(product,"DenominatorOffset")!=.2||cluster.Params.Input.Last().Name!="Plane Only")throw new Exception("Packaged Mod6 lost official plane choice.");
   }
   if(cluster.Name=="Pseudo Kleinian 4D"){
    var defaults=root.GetType().GetProperty("MarchDefaults")!.GetValue(root)!;if(Number(defaults,"Steps")!=2048)throw new Exception("Packaged 4D lost fine-hit budget.");
   }
   if(cluster.Name=="Mandalay Box V2"&&(bool)Step("MandalayFoldStep").GetType().GetProperty("Sequential")!.GetValue(Step("MandalayFoldStep"))!)throw new Exception("Packaged Box V2 lost symmetric default.");
   if(cluster.Name=="Mandalay KIFS"){
    var constant=iteration.GetType().GetProperty("JuliaConstant")!.GetValue(iteration)!;
    if(!(bool)iteration.GetType().GetProperty("Julia")!.GetValue(iteration)!||Number(iteration,"MaximumIterations")!=16||Number(constant,"X")!=-.9||Number(constant,"Y")!=.7||Number(Step("KifsEdgeFoldStep"),"Gap")!=.3)throw new Exception("Packaged KIFS lost bundled Julia preset.");
   }
   if(cluster.Name=="Pseudo Kleinian Mod 1"&&Number(Step("ScaledClampFoldStep"),"Scale")!=1)throw new Exception("Packaged Mod1 lost unit scale.");
   if(cluster.Name=="Pseudo Kleinian Mod 4"){
    var offset=Step("SignedOffsetStep").GetType().GetProperty("Offset")!.GetValue(Step("SignedOffsetStep"))!;if(Number(offset,"X")!=0||Number(offset,"Y")!=0||Number(offset,"Z")!=0)throw new Exception("Packaged Mod4 retained long-strip offset.");
   }
   if(cluster.Name=="Pseudo Kleinian Mod 7"&&Number(Step("ScaleStep"),"Factor")!=-1)throw new Exception("Packaged Mod7 lost unit inversion scale.");
  }
  if(new[]{"JosLeys-Kleinian","JosLeys-Kleinian V2","JosLeys-Kleinian V3","JosLeys-Kleinian V4"}.Contains(cluster.Name)){
   var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var iteration=root.GetType().GetProperty("Iteration")!.GetValue(root)!;
   int expected=cluster.Name.EndsWith("V3")?23:cluster.Name.EndsWith("V4")?31:200;
   if(Convert.ToInt32(iteration.GetType().GetProperty("MaximumIterations")!.GetValue(iteration))!=expected)throw new Exception("Packaged Jos core iterations lost: "+cluster.Name);
  }
  results.Add(new{name=cluster.Name,inputs=cluster.Params.Input.Count,source=origin,fieldSolved=field.GetType().FullName=="Mandelhopper.Core.FieldGraph",fieldJson=JsonSerializer.Serialize(field,field.GetType())});}
  foreach(var c in objects.Where(c=>c.Name is "Benesi Mag Transforms" or "SphereTree V4" or "SphereTree V5"))if(c.Params.Input.Count!=(ports96&&c.Name!="Benesi Mag Transforms"?10:c.Name=="Benesi Mag Transforms"?13:12))throw new Exception("Compact packaged face missing: "+c.Name);
  foreach(var c in objects.Where(c=>hybridNames.Contains(c.Name))){var inside=c.Document("");var groups=inside.Objects.OfType<GH_Group>().ToArray();var notes=inside.Objects.OfType<GH_Scribble>().ToArray();if(groups.Length<(image99||image97||customHybridNames.Contains(c.Name)||c.Name=="Mandelbox + Mandelbulb Power2"||c.Name=="Mandelbulb Power2 + Kaleidoscopic IFS"||c.Name=="Mandelbox + Box Fold Bulb Pow2"||c.Name=="Quaternion + Menger (Official)"||c.Name=="Mandelbox + Menger + Mandelbulb Power2"?3:5)||notes.Length!=groups.Length+1||groups.Any(g=>!notes.Any(n=>g.ObjectIDs.Contains(n.InstanceGuid)&&n.Text.Contains("SOURCE:"))))throw new Exception("Packaged source annotations missing: "+c.Name);if(customHybridNames.Contains(c.Name)&&!notes.Any(n=>n.Text.Contains("CUSTOM")))throw new Exception("Custom template classification missing: "+c.Name);}
  var helpers=packageLibraries[0].GetTypes().Where(t=>t.Name=="HybridContextComponent"||t.Name=="StageRepeatBeginComponent"||t.Name=="QuaternionScaleBlendComponent"||t.Name=="HybridSlotBeginComponent"||t.Name=="HybridSlotEndComponent").Select(t=>(GH_Component)Activator.CreateInstance(t)!).ToArray();if(helpers.Length!=5||helpers.Any(c=>c.SubCategory!="02 Hybrid Tools"))throw new Exception("Hybrid helper ribbon missing");
  var newHelpers=packageLibraries[0].GetTypes().Where(t=>new[]{"OfficialHybridScheduleComponent","OfficialHybridSlotBeginComponent","OfficialHybridSlotEndComponent","PreparedIfsPlaneFoldComponent"}.Contains(t.Name)).Select(t=>(GH_Component)Activator.CreateInstance(t)!).ToArray();if(newHelpers.Length!=4||newHelpers.Any(c=>c.SubCategory!="02 Hybrid Tools"))throw new Exception("New official Hybrid helper ribbon missing");
  var profileHelper=(GH_Component)Activator.CreateInstance(packageLibraries[1].GetType("Mandelhopper.Grasshopper.OfficialHybridProfileComponent")!)!;if(profileHelper.SubCategory!="02 Hybrid Tools")throw new Exception("Official Hybrid Profile ribbon missing");
  if(transform100){foreach(var c in objects){var inside=c.Document("");if(inside.Objects.OfType<GH_Group>().Count()!=3||inside.Objects.OfType<GH_Scribble>().Count()!=4)throw new Exception("Transform source annotations lost");}var helpers100=packageLibraries[0].GetTypes().Where(t=>t.GetField("OfficialTransformKey")!=null).Select(t=>(GH_Component)Activator.CreateInstance(t)!).ToArray();if(helpers100.Length!=4||helpers100.Any(c=>c.SubCategory!="02 Transform Tools"))throw new Exception("Transform tools ribbon missing");}
  if(image99){var counts=new Dictionary<string,int>{{"Box Fold Bulb Pow2 V2",5},{"Box Fold Bulb Pow2 V3",9},{"Box Fold Quaternion",8},{"Box Fold Bulb V4",3}};foreach(var c in objects){var content=c.Document("");if(content.Objects.OfType<GH_Group>().Count()!=counts[c.Name]||content.Objects.OfType<GH_Scribble>().Count()<counts[c.Name]+1)throw new Exception("Image99 source sections lost");}string[] image99Helpers=["QuaternionMeanScale4Component","ProductsPreserveWComponent","SphericalPowerPreserveWComponent"];var components=packageLibraries[0].GetTypes().Where(t=>image99Helpers.Contains(t.Name)).Select(t=>(GH_Component)Activator.CreateInstance(t)!).ToArray();if(components.Length!=3||components.Any(c=>c.SubCategory!="02 Hybrid Tools"))throw new Exception("Image99 helper ribbon missing");}
  if(image97){string[] names=["BenesiOriginalSquareComponent","SinusoidalAxisOffsetComponent","CylindricalMapComponent","SurfFoldSwitchComponent","OfficialDistancePolicyComponent","EntryRadialDerivativeComponent"];var components=packageLibraries[0].GetTypes().Where(t=>names.Contains(t.Name)).Select(t=>(GH_Component)Activator.CreateInstance(t)!).ToArray();if(components.Length!=6||components.Any(c=>c.SubCategory!="02 Hybrid Tools"))throw new Exception("New97 helper ribbon missing");}
  if(results.Count!=(selection?.Count??161))throw new Exception("Wrong package solve scope.");
  var draftResults=new List<object>();var draftFolder=Path.Combine(package,"Examples","Field Detail Drafts");
  if(Directory.Exists(draftFolder)){
   var helper=(GH_Component)Activator.CreateInstance(packageLibraries[1].GetType("Mandelhopper.Grasshopper.FieldDetailThicknessComponent")!)!;if(helper.SubCategory!="02 Hybrid Tools")throw new Exception("Field detail helper ribbon missing");
   foreach(var path in Directory.GetFiles(draftFolder,"*.ghuser")){var user=new GH_UserObject(path);user.ReadFromFile();if(user.InstantiateObject() is not GH_Cluster c||user.Description.SubCategory!="03 Hybrid Clusters"||c.Params.Input.Count!=6||c.Document("").Objects.OfType<GH_Group>().Count()!=3||c.Document("").Objects.OfType<GH_Scribble>().Count()!=3||c.Document("").Objects.OfType<GH_Cluster>().Count()!=2)throw new Exception("Package draft native structure lost");using var draftDoc=new GH_Document{Enabled=true};draftDoc.AddObject(c,false);draftDoc.NewSolution(true);var goo=c.Params.Output[0].VolatileData.AllData(true).Single();var field=goo.GetType().GetProperty("Value")!.GetValue(goo)!;var root=field.GetType().GetProperty("Root")!.GetValue(field)!;var cutter=root.GetType().GetProperty("B")!.GetValue(root)!;if(cutter.GetType().Name!="FieldThicknessNode"||(double)cutter.GetType().GetProperty("Thickness")!.GetValue(cutter)! !=.025)throw new Exception("Package draft lost detail node");draftResults.Add(new{name=c.Name,solved=true,accepted=false});}
   if(draftResults.Count!=3)throw new Exception("Three optional Field drafts missing");
  }
  Assembly.LoadFrom(Path.Combine(package,"Mandelhopper.Backends.OpenCl.dll"));
  var assemblies=AppDomain.CurrentDomain.GetAssemblies().Where(a=>a.GetName().Name?.StartsWith("Mandelhopper")==true&&!a.IsDynamic).Select(a=>new{name=a.GetName().Name,path=a.Location,version=a.GetName().Version!.ToString()}).ToArray();
  if(assemblies.Length<5 || assemblies.Any(a=>a.version!=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(package,"manifest.yml")),@"(?m)^version:\s*([\d.]+)").Groups[1].Value+".0"))throw new Exception("Missing or wrong-version package dependencies: "+JsonSerializer.Serialize(assemblies));
  if(assemblies.Any(a=>!Path.GetFullPath(a.path).StartsWith(package+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))throw new Exception("A package dependency came from the source checkout.");
  var version=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(package,"manifest.yml")),@"(?m)^version:\s*([\d.]+)").Groups[1].Value;Directory.CreateDirectory("artifacts");File.WriteAllText($"artifacts/{(Environment.GetEnvironmentVariable("MANDELHOPPER_PROFILE_AUDIT")=="1"?"package-profile-audit":"package-host-validation")}-{version}.json",JsonSerializer.Serialize(new{package,objects=results,drafts=draftResults,assemblies,independentPackageHostPassed=true,solveScope=mod1Shell101?"mod1Shell101 one affected UserObject":transform100?"transform100 four new UserObjects":image99?"image99 four new UserObjects":image97?"image97 five new UserObjects":ports96?"ports96 modified UserObjects":scoped?"hybrid95 two affected objects":"full catalog",installed=false,viewportAccepted=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"PASS independent package host: {results.Count} native UserObjects solved; all matching-version assemblies loaded from package files.");
 }
}


