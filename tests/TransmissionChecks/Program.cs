// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Text.Json;
using System.Drawing;
using Mandelhopper.Core;
using Mandelhopper.Orbit;
using Mandelhopper.Backends.OpenCl;
var output="artifacts/transmission105";Directory.CreateDirectory(output);
void Assert(bool b,string text){if(!b)throw new Exception(text);}
foreach(var bad in new[]{new TransmissionMaterialControls(-1),new TransmissionMaterialControls(double.NaN),new TransmissionMaterialControls(1,0),new TransmissionMaterialControls(1,1,AbsorptionDensity:-1),new TransmissionMaterialControls(1,1,MaximumInterfaces:100)}){bool rejected=false;try{bad.Validate();}catch(ArgumentException){rejected=true;}Assert(rejected,"invalid settings accepted");}
var oldMaterial=JsonSerializer.Deserialize<MaterialControls>("{\"Shading\":0.5}")!;Assert(oldMaterial.Transmission is null,"old material not opaque");oldMaterial.Validate();
var transmission=new TransmissionMaterialControls(1,1,AbsorptionDensity:1,AbsorptionColor:new(0,1,1));Assert(JsonSerializer.Deserialize<TransmissionMaterialControls>(JsonSerializer.Serialize(transmission))==transmission,"json roundtrip");
var device=OpenClMandelbulb.EnumerateGpuDevices().First(d=>d.Vendor.Contains("NVIDIA"));
var records=new List<object>();var timer=Stopwatch.StartNew();
using var gpu=new OpenClMandelbulb(device,Console.WriteLine,false,false,false,-1,true);
records.Add(new{initializationMs=timer.Elapsed.TotalMilliseconds,gpu.ProgramCacheHit,gpu.ProgramBuildMilliseconds,gpu.ProgramWaitMilliseconds});
if(args.Contains("--cache-only")){Assert(gpu.ProgramCacheHit&&gpu.ProgramBuildMilliseconds<2000,"fresh process cache/JIT reuse failed");File.WriteAllText(output+"/fresh-process-cache.json",JsonSerializer.Serialize(new{gpu.ProgramCacheHit,gpu.ProgramBuildMilliseconds,gpu.ProgramWaitMilliseconds,gpu.DriverJitCachePath}));Console.WriteLine("PASS fresh-process transmission PTX/JIT reuse");return;}

var sphere=new FieldGraph(new PrimitiveFieldNode(new ScenePrimitive{Enabled=true,Kind=PrimitiveKind.Sphere,Dimensions=new(1,1,1)}));
int w=129,h=97,center=((h/2)*w+w/2)*8;
var camera=RayCamera.LookAt(new(0,-4,0),new(0,0,0),w,h);
var q=new PreviewQuality(512,20,DetailLevel:8,PolynomialDistanceMethod:PolynomialDistanceMethod.OfficialAnalytic);
var bg=new BackgroundControls(ThreeColors:false,Color1:new(.7,.6,.5,1),Alpha:1);
var lighting=new LightingControls(Enabled:false,Visibility:0,CastShadows:false);
var dark=new MaterialControls(SurfaceColor:new(0,0,0,1),PlasticSpecular:false,Metallic:false,Transmission:new(1,1));
RenderFrame Render(string name,MaterialControls mat,BackgroundControls? background=null,RayCamera? cam=null,FieldGraph? field=null){timer.Restart();var f=gpu.RenderField(field??sphere,cam??camera,w,h,q,background??bg,material:mat,lighting:lighting,rowsPerDispatch:8);Assert(f.Pixels.All(float.IsFinite),name+" nonfinite");records.Add(new{name,ms=timer.Elapsed.TotalMilliseconds,center=f.Pixels.Skip(center).Take(5).ToArray()});using var bmp=new Bitmap(w,h);for(int y=0;y<h;y++)for(int x=0;x<w;x++){int k=(y*w+x)*8;int B(float v)=>(int)(Math.Clamp(v,0,1)*255);bmp.SetPixel(x,y,Color.FromArgb(B(f.Pixels[k+3]),B(f.Pixels[k]),B(f.Pixels[k+1]),B(f.Pixels[k+2])));}bmp.Save(output+"/"+name+".png");return f;}
var straight=Render("straight",dark);Assert(Math.Abs(straight.Pixels[center]-.7)<.005,"straight ray did not exit: "+straight.Pixels[center]);Assert(straight.Pixels[center+4]>2.9&&straight.Pixels[center+4]<3.1,"first surface depth lost");
var absorbed=Render("absorption",dark with{Transmission=transmission});Assert(Math.Abs(absorbed.Pixels[center]/straight.Pixels[center]-Math.Exp(-2))<.015,"Beer Lambert sphere thickness wrong");Assert(Math.Abs(absorbed.Pixels[center+1]-.6)<.005,"unabsorbed channel wrong");
var partial=Render("half",dark with{Transmission=new(.5,1)});Assert(Math.Abs(partial.Pixels[center]-.7*.25)<.01,"surface opacity not applied twice");
var alpha=Render("alpha",dark,bg with{Alpha=0});Assert(alpha.Pixels[center+3]<.001,"fully clear alpha wrong");
var alphaHalf=Render("alpha-half",dark with{Transmission=new(.5,1)},bg with{Alpha=0});Assert(Math.Abs(alphaHalf.Pixels[center+3]-.75)<.005,"partial alpha wrong");
var alphaAbs=Render("alpha-absorption",dark with{Transmission=transmission},bg with{Alpha=0});Assert(alphaAbs.Pixels[center+3]>.25&&alphaAbs.Pixels[center+3]<.35,"colored absorption alpha lost");
var noAbs=Render("no-absorption",dark with{Transmission=transmission with{AbsorptionDensity=0}});Assert(noAbs.Pixels.SequenceEqual(straight.Pixels),"density zero should disable absorption");
var gradient=bg with{ThreeColors=true,Color1=new(1,0,0,1),Color2=new(0,1,0,1),Color3=new(0,0,1,1)};
var refracted=Render("glass",dark with{Transmission=new(1,1.5)},gradient);var unrefracted=Render("gradient-straight",dark,gradient);Assert(refracted.Pixels.Zip(unrefracted.Pixels,(a,b)=>Math.Abs(a-b)).Sum()>1,"IOR has no image effect");
// Independent analytic Snell oracle for a unit sphere and gradient background.
Vector4d Refract(Vector4d v,Vector4d n,double eta){double co=-Vector4d.Dot(v,n);return (v*eta+n*(eta*co-Math.Sqrt(1-eta*eta*(1-co*co)))).Unit;}
int px=w/2+10,py=h/2+8;
double sx=camera.Left+(camera.RightExtent-camera.Left)*(px+.5)/w,sy=camera.Top+(camera.Bottom-camera.Top)*(py+.5)/h;
var ray=(camera.Forward*camera.Near+camera.Right*sx+camera.Up*sy).Unit;
double sphereDot=Vector4d.Dot(camera.Eye,ray),near=-sphereDot-Math.Sqrt(sphereDot*sphereDot-(Vector4d.Dot(camera.Eye,camera.Eye)-1));
var entry=camera.Eye+ray*near;var internalRay=Refract(ray,entry.Unit,1/1.5);
double length=-2*Vector4d.Dot(entry,internalRay);var exit=entry+internalRay*length;var exitRay=Refract(internalRay,exit.Unit*(-1),1.5);
var expected=exitRay.Z<0?new Vector4d(0,1+exitRay.Z,-exitRay.Z):new Vector4d(exitRay.Z,1-exitRay.Z,0);
int oracle=(py*w+px)*8;Assert(Math.Abs(refracted.Pixels[oracle]-expected.X)<.025&&Math.Abs(refracted.Pixels[oracle+1]-expected.Y)<.025&&Math.Abs(refracted.Pixels[oracle+2]-expected.Z)<.025,"Snell sphere oracle mismatch actual="+string.Join(",",refracted.Pixels.Skip(oracle).Take(3))+" expected="+expected);
var tir=Render("total-internal-reflection",dark with{Transmission=new(1,1.5)},cam:RayCamera.LookAt(new(0,.9,0),new(1,.9,0),w,h));Assert(tir.Pixels[center]<.001&&tir.Pixels[center+3]>.99,"TIR leaked out of sphere");
var inside=Render("camera-inside",dark,cam:RayCamera.LookAt(new(0,0,0),new(0,1,0),w,h));Assert(Math.Abs(inside.Pixels[center]-.7)<.005,"camera inside failed exit");
var capped=Render("interface-cap",dark with{Transmission=new(1,1,MaximumInterfaces:2)});Assert(capped.Pixels[center+3]>.99&&capped.Pixels[center]<.001,"interface cap leaked background");
// Actual unsigned fractal entry/exit with a bounded workload. Does not solve any GH object.
var recipe=Recipes.Mandelbulb();var bulb=new FieldGraph(new OrbitProgramFieldNode(recipe.Program,new(){MaximumIterations=20,AddConstant=false,Bailout=recipe.Bailout},recipe.Distance,recipe.Color));
Render("bulb-glass",dark with{Transmission=new(.95,1.35,AbsorptionDensity:.2,AbsorptionColor:new(.2,.8,1))},gradient,RayCamera.LookAt(new(4,-5,3),new(0,0,0),w,h),bulb);
// Full-resolution performance is recorded separately from source/JIT initialization.
foreach(var fullMaterial in new[]{dark,dark with{Transmission=new(.95,1.5,AbsorptionDensity:.5,AbsorptionColor:new(.1,.7,1))}}){timer.Restart();var full=gpu.RenderField(sphere,RayCamera.LookAt(new(0,-4,0),new(0,0,0),1321,725),1321,725,q,gradient,material:fullMaterial,lighting:lighting,rowsPerDispatch:8);Assert(full.Pixels.All(float.IsFinite),"full resolution nonfinite");records.Add(new{fullResolution="1321x725",ior=fullMaterial.Transmission!.IndexOfRefraction,ms=timer.Elapsed.TotalMilliseconds});}
using(var opaque=new OpenClMandelbulb(device)){var a=opaque.RenderField(sphere,camera,w,h,q,bg,material:dark with{Transmission=null},lighting:lighting);var b=opaque.RenderField(sphere,camera,w,h,q,bg,material:dark with{Transmission=new()},lighting:lighting);Assert(a.Pixels.SequenceEqual(b.Pixels),"T=0 changed opaque");}
File.WriteAllText(output+"/gpu.json",JsonSerializer.Serialize(new{records,checks="Snell/IOR effect, Beer-Lambert thickness, entry/exit, transparent alpha, capped paths, unsigned fractal, opaque equality",ghUserObjectsSolved=0,liveRhinoAccepted=false},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("PASS targeted transmission GPU tests");
