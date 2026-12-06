// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Text;
using System.Text.Json;
using Mandelhopper.OfficialCore;
const string Root="artifacts/official-core";
var registry=JsonDocument.Parse(File.ReadAllText(Root+"/generated/registry.json"));var formulas=registry.RootElement.GetProperty("formulas").EnumerateArray().ToArray();
var schema=JsonDocument.Parse(File.ReadAllText("src/Mandelhopper.Core/Resources/Mandelbulber234Parameters.json"));var parameters=new List<OfficialParameterValue>();
foreach(var entry in schema.RootElement.GetProperty("groups").GetProperty("fractal").EnumerateObject()){
 var spec=entry.Value;var text=spec.GetProperty("default").GetString();if(text is null)continue;string kind=spec.GetProperty("kind").GetString()!;double[] v;
 if(kind=="boolean")v=[text=="true"?1:0];else if(kind=="enum"){var choices=spec.GetProperty("options").EnumerateArray().Select(x=>x.GetString()).ToArray();int n=Array.IndexOf(choices,text);v=[n>=0?n:double.Parse(text,CultureInfo.InvariantCulture)];}
 else{try{v=text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(x=>double.Parse(x.Replace(',','.'),CultureInfo.InvariantCulture)).ToArray();}catch(FormatException){continue;}}
 if(v.Length is >0 and <=4){v=v.Concat(new double[4-v.Length]).ToArray();parameters.Add(new(entry.Name,v[0],v[1],v[2],v[3]));}
}
var checks=new List<string>();void Check(bool yes,string text){if(!yes)throw new Exception(text);checks.Add(text);Console.WriteLine("PASS "+text);}
if(args.Contains("--composition"))CompositionChecks.Run(Check);
using var context=new OfficialCoreContext(parameters);var block=context.PackOpenClParameters();Check(block.Length==6384,"official constructor + generated GPU parameter ABI");
foreach(var formula in formulas){int id=formula.GetProperty("id").GetInt32();var meta=OfficialCoreContext.Metadata(id);Check(meta==OfficialGpuSources.Metadata(id)&&meta.Id==id&&meta.Bailout==formula.GetProperty("defaultBailout").GetDouble(),"official registered identity/bailout "+id);}
double[] State(double[] z){var s=new double[24];Array.Copy(z,0,s,1,4);Array.Copy(z,0,s,5,4);Array.Copy(z,0,s,9,4);s[13]=1;s[14]=Math.Sqrt(z.Sum(x=>x*x));s[15]=1;s[17]=1000;s[18]=1;s[19]=parameters.Single(p=>p.Key=="mandelbox_scale").X;s[21]=1;s[23]=1000;return s;}
bool missing=false;try{using var bad=new OfficialCoreContext(parameters.Where(p=>p.Key!="power"));}catch(InvalidOperationException e){missing=e.Message.Contains("power");}Check(missing,"missing parameter fails explicitly, never defaults to zero");
var rawSmoke=new List<object>();foreach(var formula in formulas.Where(f=>f.GetProperty("sourceKey").GetString()!="custom")){
 int id=formula.GetProperty("id").GetInt32();double[] z=[.31,-.27,.45,.13];var state=State(z);context.Step(id,z,state);rawSmoke.Add(new{id,finite=z.All(double.IsFinite)&&state.All(double.IsFinite)});
}Check(rawSmoke.Count==formulas.Length-1,"all precompiled raw CPU formula entries callable through one API");
var nondefaults=parameters.Select(p=>p.Key switch{"power"=>p with{X=5},"alpha_angle_offset"=>p with{X=17},"beta_angle_offset"=>p with{X=-11},"IFS_enabled_0"=>p with{X=1},"IFS_direction_0"=>p with{X=2,Y=-3,Z=4},"IFS_rotations_0"=>p with{X=23,Y=-17,Z=31},"IFS_rotation_enabled"=>p with{X=1},"IFS_rotation"=>p with{X=11,Y=29,Z=-13},"transf_rotation"=>p with{X=17,Y=-23,Z=31},"transf_scale"=>p with{X=-1.4},"mandelbox_scale"=>p with{X=-2},_=>p}).ToArray();
if(args.Contains("--scene")){
 var examples=JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText("artifacts/fract136/examples.json"))!;
 foreach(int index in new[]{360,366,447}){var original=Mandelhopper.Core.FractStore.Read(examples[index].GetProperty("path").GetString()!);var scene=Mandelhopper.Core.FractScenes.Read(original);Check(scene.CanRender,"generic native scene import "+index+": "+string.Join("|",scene.Issues.Where(i=>i.Blocking).Select(i=>i.Key)));
 var built=Mandelhopper.Core.FractNative.Build(scene.Field!,scene.Camera!,scene.Preset,scene.Width,scene.Height);Check(built.Success,"generic source/nine-slot export "+index+": "+string.Join("|",built.Issues.Select(i=>i.Key+":"+i.Message)));
 var restored=Mandelhopper.Core.FractScenes.Read(built.Document!);Check(restored.CanRender,"generic exported scene import "+index+": "+string.Join("|",restored.Issues.Where(i=>i.Blocking).Select(i=>i.Key)));
 var before=scene.Field!.Root.PostOrder().OfType<Mandelhopper.Core.OrbitProgramFieldNode>().SelectMany(n=>n.Program.Steps).OfType<Mandelhopper.Orbit.OfficialKernelStep>().ToArray();var after=restored.Field!.Root.PostOrder().OfType<Mandelhopper.Core.OrbitProgramFieldNode>().SelectMany(n=>n.Program.Steps).OfType<Mandelhopper.Orbit.OfficialKernelStep>().ToArray();Check(before.Length==after.Length&&before.Zip(after).All(p=>p.First.FormulaId==p.Second.FormulaId&&p.First.ParameterBlock.SequenceEqual(p.Second.ParameterBlock)),"official parameter block roundtrip exact "+index);
 }
}
if(args.Contains("--gpu")){
 using var gpu=new GpuProbe(GpuProbe.Devices()[0],true);int[] chosen=[2,7,8,10,21,117,250,255,1001,1002,1003,1638];
 var source=new StringBuilder(File.ReadAllText(Root+"/generated/Gpu/Support.cl"));foreach(var f in formulas.Where(f=>f.TryGetProperty("gpuSource",out _)))source.AppendLine(File.ReadAllText(Root+"/generated/Gpu/"+f.GetProperty("id")+".cl"));
 source.AppendLine("__kernel void probe(__global const float4*points,__constant float*data,__global float*out){int q=get_global_id(0);__constant sFractalCl*f=(__constant sFractalCl*)data;float4 z=points[q];sExtendedAuxCl a={0};a.c=z;a.const_c=z;a.old_z=z;a.pos_neg=1;a.r=length(z);a.DE=1;a.dist=1000;a.pseudoKleinianDE=1;a.actualScale=f->mandelbox.scale;a.color=1;a.temp1000=1000;switch((int)data[1596]){");
 foreach(int id in chosen){var f=formulas.Single(x=>x.GetProperty("id").GetInt32()==id);source.AppendLine($"case {id}:z={f.GetProperty("gpuFunction").GetString()}(z,f,&a);break;");}
 source.AppendLine("}vstore4(z,0,out+q*8);out[q*8+4]=a.DE;out[q*8+5]=a.dist;out[q*8+6]=a.color;out[q*8+7]=sizeof(sFractalCl);}");
 File.WriteAllText(Root+"/generated/validation.cl",source.ToString());var seeds=new[]{new double[]{.31,-.27,.45,.13},new double[]{.71,.33,-.21,.07}};
 foreach(var values in new[]{parameters.ToArray(),nondefaults}){using var core=new OfficialCoreContext(values);byte[] bytes=core.PackOpenClParameters();var constants=new float[bytes.Length/4+1];Buffer.BlockCopy(bytes,0,constants,0,bytes.Length);foreach(int id in chosen){constants[^1]=id;var output=gpu.Run(source.ToString(),"probe",seeds.SelectMany(z=>z.Select(x=>(float)x)).ToArray(),constants,true);for(int i=0;i<seeds.Length;i++){double[] z=seeds[i].ToArray(),state=State(z);state[19]=values.Single(p=>p.Key=="mandelbox_scale").X;core.Step(id,z,state);var expected=z.Concat(new[]{state[15],state[17],state[21],(double)bytes.Length}).ToArray();for(int j=0;j<8;j++){double actual=output[i*8+j],reference=expected[j];if(!double.IsFinite(reference)||!double.IsFinite(actual)){Check(double.IsNaN(actual)==double.IsNaN(reference)&&double.IsInfinity(actual)==double.IsInfinity(reference),$"official CPU/GPU nonfinite classification {id}/{j}");continue;}Check(Math.Abs(actual-reference)<=.002*Math.Max(1,Math.Abs(reference)), $"official CPU/GPU parity {id}/{i}/{j}");}}}}
}
if(args.Contains("--render")){
 using var engine=new Mandelhopper.Backends.OpenCl.OpenClMandelbulb(Mandelhopper.Backends.OpenCl.OpenClMandelbulb.EnumerateGpuDevices()[0],Console.WriteLine);
 foreach(int id in args.Contains("--default-render")?new[]{2}:args.Contains("--all-render")?new[]{21,3}:new[]{21}){
  var meta=OfficialCoreContext.Metadata(id);var step=new Mandelhopper.Orbit.OfficialKernelStep(id,context.PackOpenClParameters(),meta.AnalyticFunction,meta.DeType,OfficialGpuSources.FormulaHash(id),CoreContract:OfficialGpuSources.Contract);
  var program=new Mandelhopper.Orbit.OrbitProgram().Append(step);var field=new Mandelhopper.Core.FieldGraph(new Mandelhopper.Core.OrbitProgramFieldNode(program,new(){AddConstant=false,MaximumIterations=1,Bailout=1000000,InitialW=.13},Mandelhopper.Orbit.DistanceProfile.Logarithmic));
  var positions=new[]{new Mandelhopper.Core.Vector4d(.31,-.27,.45),new Mandelhopper.Core.Vector4d(.71,.33,-.21)};var samples=engine.EvaluateFieldGraph(positions,field);
  for(int i=0;i<positions.Length;i++){double[] z=[positions[i].X,positions[i].Y,positions[i].Z,.13];var state=State(z);context.Step(id,z,state);var target=new Mandelhopper.Core.Vector4d(z[0],z[1],z[2],z[3]);Check((samples[i].Z-target).Length<.001&&Math.Abs(samples[i].Derivative-state[15])<.001,"existing renderer generic official packet matches CPU "+id+"/"+i);}
  var shape=new Mandelhopper.Core.FieldGraph(new Mandelhopper.Core.OrbitProgramFieldNode(program.Append(new Mandelhopper.Orbit.CPixelStep(new(1,1,1,1))),new(){AddConstant=false,MaximumIterations=30,Bailout=10},Mandelhopper.Orbit.DistanceProfile.Logarithmic));
  var frame=engine.RenderField(shape,Mandelhopper.Core.RayCamera.LookAt(new(4,-5,3),new(),65,49),65,49,new Mandelhopper.Core.PreviewQuality(512,30),new Mandelhopper.Core.BackgroundControls(Alpha:1),lighting:new Mandelhopper.Core.LightingControls(CastShadows:false),ambientOcclusion:new Mandelhopper.Core.AmbientOcclusionControls(Enabled:false));
  Check(frame.HitCount>0&&frame.Pixels.All(float.IsFinite),"generic official core finite existing ray-march render "+id);string image=Path.GetFullPath(Root+"/render-"+id+".png");File.Delete(image);Mandelhopper.Core.PngWriter.Save(frame,image);
 }
}
File.WriteAllText(Root+"/checks.json",JsonSerializer.Serialize(new{checks,rawSmoke,gpu=args.Contains("--gpu"),nativeEntries=formulas.Length,gpuEntries=formulas.Count(f=>f.TryGetProperty("gpuSource",out _)),allOpenClBodiesParsed=args.Contains("--gpu"),nativeBytes=block.Length,userObjectSolves=0,installedVersionChanged=false},new JsonSerializerOptions{WriteIndented=true}));
