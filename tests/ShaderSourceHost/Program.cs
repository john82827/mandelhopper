using System.Reflection;using System.Security.Cryptography;using System.Text;using System.Text.Json;
string folder=Path.GetFullPath(args[0]);AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>{string file=Path.Combine(folder,new AssemblyName(e.Name).Name+".dll");return File.Exists(file)?Assembly.LoadFrom(file):null;};
var a=Assembly.LoadFrom(Path.Combine(folder,"Mandelhopper.Backends.OpenCl.dll"));var t=a.GetType("Mandelhopper.Backends.OpenCl.OpenClMandelbulb")!;var flags=BindingFlags.NonPublic|BindingFlags.Static;
string F(string n)=>(string)t.GetField(n,flags)!.GetValue(null)!;string Call(string n,params object[] values)=>(string)t.GetMethod(n,flags)!.Invoke(null,values)!;
using var stream=a.GetManifestResourceStream("Mandelhopper.Upstream.mandelbulb.cl")!;using var reader=new StreamReader(stream);string source=string.Join("\n",F("Prefix"),reader.ReadToEnd(),F("Suffix"),Call("PolynomialSource"),F("FieldAndRenderSource"),F("RenderSource"));
var results=new List<object>();foreach(string mode in new[]{"general","box","kleinian4d"}.Concat(Enumerable.Range(0,int.Parse(args[2])).Select(i=>"abox"+i))){string s=source;bool abox=mode.StartsWith("abox");int j=abox?int.Parse(mode[4..]):-1;if(mode=="box"||mode=="kleinian4d"||abox&&j<13)s=s.Replace("||(int)p[0]==198","");if(abox)s=j<2?Call("AboxOnlyLegacyProgramSource",s):Call("AboxOnlyProgramSource",s,j);if(mode=="box")s=Call("BoxProgramSource",s);if(mode=="kleinian4d")s=Call("Kleinian4DProgramSource",s);if(mode=="general"||mode=="abox42")s=Call("Mod1HitAccuracySource",s);if(mode=="general"&&t.GetMethod("JosOriginalHitAccuracySource",flags) is not null)s=Call("JosOriginalHitAccuracySource",s);if(mode=="general"&&t.GetMethod("FieldTransformShaderSource",flags) is not null)s=Call("FieldTransformShaderSource",s);results.Add(new{mode,sha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))),length=s.Length});}
if(args.Contains("--transmission")){string opaque=Call("Mod1HitAccuracySource",source);if(t.GetMethod("JosOriginalHitAccuracySource",flags) is not null)opaque=Call("JosOriginalHitAccuracySource",opaque);if(t.GetMethod("FieldTransformShaderSource",flags) is not null)opaque=Call("FieldTransformShaderSource",opaque);string transparent=(string)a.GetType("Mandelhopper.Backends.OpenCl.TransmissionShaderSource")!.GetMethod("Build",BindingFlags.Public|BindingFlags.Static)!.Invoke(null,[opaque])!;results.Add(new{mode="transmission-general",sha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(transparent))),length=transparent.Length});}
if(args.Contains("--transmission42")){string opaque=Call("Mod1HitAccuracySource",Call("AboxOnlyProgramSource",source,42));string transparent=(string)a.GetType("Mandelhopper.Backends.OpenCl.TransmissionShaderSource")!.GetMethod("Build",BindingFlags.Public|BindingFlags.Static)!.Invoke(null,[opaque])!;results.Add(new{mode="transmission-abox42",sha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(transparent))),length=transparent.Length});}
if(args.Contains("--gi")){
 string opaque=Call("Mod1HitAccuracySource",source);
 if(t.GetMethod("JosOriginalHitAccuracySource",flags)is not null)opaque=Call("JosOriginalHitAccuracySource",opaque);
 if(t.GetMethod("FieldTransformShaderSource",flags)is not null)opaque=Call("FieldTransformShaderSource",opaque);
 var builder=a.GetType("Mandelhopper.Backends.OpenCl.GlobalIlluminationShaderSource")!.GetMethod("Build",BindingFlags.Static|BindingFlags.Public)!;
 foreach(bool transmission in new[]{false,true}){
  string input=transmission?(string)a.GetType("Mandelhopper.Backends.OpenCl.TransmissionShaderSource")!.GetMethod("Build",BindingFlags.Public|BindingFlags.Static)!.Invoke(null,[opaque])!:opaque;
  string s=(string)builder.Invoke(null,[input,transmission])!;
  string mode=transmission?"gi-transmission-general":"gi-general";
  results.Add(new{mode,sha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))),length=s.Length});
  if(args.Contains("--dump-gi"))File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[1])!,mode+".cl"),s);
 }
}
if(args.Contains("--nebula")){
 var orbit=Assembly.LoadFrom(Path.Combine(folder,"Mandelhopper.Orbit.dll"));var recipe=orbit.GetType("Mandelhopper.Orbit.Recipes")!.GetMethod("Mandelbulb",new[]{typeof(double)})!.Invoke(null,[8d])!;var program=recipe.GetType().GetProperty("Program")!.GetValue(recipe)!;string s=(string)a.GetType("Mandelhopper.Backends.OpenCl.NebulaShaderSource")!.GetMethod("Build")!.Invoke(null,[program])!;results.Add(new{mode="nebula-default-bulb8",sha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))),length=s.Length});
}
if(args.Contains("--nine")){
 string opaque=Call("FieldTransformShaderSource",Call("JosOriginalHitAccuracySource",Call("Mod1HitAccuracySource",source)));
 var nb=a.GetType("Mandelhopper.Backends.OpenCl.NineHybridShaderSource")!.GetMethod("Build",BindingFlags.Public|BindingFlags.Static)!;
 opaque=(string)nb.Invoke(null,[opaque])!;
 foreach(bool gi in new[]{false,true})foreach(bool transmission in new[]{false,true}){
  string s=transmission?(string)a.GetType("Mandelhopper.Backends.OpenCl.TransmissionShaderSource")!.GetMethod("Build")!.Invoke(null,[opaque])!:opaque;
  if(gi)s=(string)a.GetType("Mandelhopper.Backends.OpenCl.GlobalIlluminationShaderSource")!.GetMethod("Build")!.Invoke(null,[s,transmission])!;
  string mode="nine-"+(gi?"gi-":"")+(transmission?"transmission-":"")+"general";
  results.Add(new{mode,sha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))),length=s.Length});
 }
}
File.WriteAllText(args[1],JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("PASS shader source hashes "+results.Count);
