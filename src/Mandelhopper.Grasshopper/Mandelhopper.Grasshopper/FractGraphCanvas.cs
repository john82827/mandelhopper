// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using GH_IO.Serialization;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

/// <summary>Authoring only. No user-document writes, solution scheduling, viewport or GPU access.</summary>
internal sealed class FractGraphCanvas : IDisposable
{
 internal readonly GH_Document Document = new();
 internal FractGraphCanvas(){}
 internal FractGraphCanvas(byte[] data){var archive=new GH_Archive();if(!archive.Deserialize_Binary(data)||!archive.ExtractObject(Document,"Definition"))throw new InvalidDataException("Generated GH file could not be read back.");Document.RepairProxySources();}
 internal readonly List<string> Notes = new();
 internal bool AllowRgb8;
 internal readonly List<(string Path,Guid Object)> Bindings = new();
 readonly Dictionary<Guid,int> columns=new();
 int row;
 internal T Add<T>(T obj,string label,int column=0) where T:IGH_DocumentObject
 {
  obj.CreateAttributes();obj.NickName=label;obj.Attributes.Pivot=new PointF(column*420,row++*65);
  if(obj is GH_Component c)foreach(var input in c.Params.Input)if(input.SourceCount>0)throw new InvalidOperationException("Fresh component has inherited sources.");
  Document.AddObject(obj,false);columns[obj.InstanceGuid]=column;return obj;
 }
 internal GH_Component Component(Type type,string label,int column=1)=>Add((GH_Component)(Activator.CreateInstance(type)??throw new ArgumentException(type.FullName)),label,column);
 internal GH_Component Native(Guid id,string label,int column=1)=>Add(Instances.ComponentServer.EmitObject(id) as GH_Component??throw new NotSupportedException("Native Grasshopper component unavailable: "+id),label,column);
 internal void Wire(GH_Component component,int input,IGH_Param source,string path)
 {
  component.Params.Input[input].AddSource(source);Bindings.Add((path,source.InstanceGuid));
 }
 internal IGH_Param Text(string label,string value)
 {
  var panel=Add(new GH_Panel(),label);panel.UserText=value;panel.Properties.Colour=Color.FromArgb(255,255,255,185);return panel;
 }
 internal IGH_Param Number(string label,double value,bool integer=false)
 {
  if(!double.IsFinite(value))throw new ArgumentException("Nonfinite control: "+label);
  // A GH Number parameter preserves magnitudes/precision outside Slider's Decimal representation.
  if(Math.Abs(value)>1e24||value!=0&&Math.Abs(value)<1e-20){var exact=Add(new Param_Number(),label);exact.SetPersistentData(value);Notes.Add(label+": exact native Number parameter, outside practical Slider decimal range.");return exact;}
  var slider=new GH_NumberSlider();slider.Expression="";
  decimal n=(decimal)value;slider.Slider.Minimum=Math.Min(n,0);slider.Slider.Maximum=Math.Max(integer?10:1,Math.Abs(n)*2);
  slider.Slider.DecimalPlaces=integer?0:Math.Min(20,Math.Max(6,value==0?6:16-(int)Math.Floor(Math.Log10(Math.Abs(value)))));
  slider.Slider.Type=integer?global::Grasshopper.GUI.Base.GH_SliderAccuracy.Integer:global::Grasshopper.GUI.Base.GH_SliderAccuracy.Float;
  slider.SetSliderValue(n);
  slider.CollectData();slider.ComputeData();var emitted=slider.VolatileData.AllData(true).OfType<GH_Number>().Select(v=>v.Value).Single();
  if(emitted!=value){var exact=Add(new Param_Number(),label+" (exact)");exact.SetPersistentData(value);Notes.Add(label+": native Number retains precision beyond Slider decimal places.");return exact;}
  return Add(slider,label);
 }
 internal IGH_Param FilePath(string label,string value){var p=Add(new Param_FilePath(),label);p.SetPersistentData(value);return p;}
 internal IGH_Param Boolean(string label,bool value)=>Add(new GH_BooleanToggle{Value=value},label);
 internal IGH_Param Button(string label)=>Add(new GH_ButtonObject(),label);
 internal IGH_Param Choices(string label,IEnumerable<(string Name,string Expression)> items,string selected)
 {
  var list=Add(new GH_ValueList(),label);list.ListMode=GH_ValueListMode.DropDown;list.ListItems.Clear();
  foreach(var (name,expression) in items)list.ListItems.Add(new GH_ValueListItem(name,expression){Selected=expression==selected});
  if(list.ListItems.Count(x=>x.Selected)!=1)throw new ArgumentException("Value List selection missing/ambiguous: "+label);
  return list;
 }
 internal IGH_Param Vector(string label,Vector4d value,bool point=false)
 {
  if(value.W!=0) return Text(label,FractDocument.FormatVector(value));
  var node=Native(new(point?"3581f42a-9592-4549-bd6b-1c0fc39d067b":"56b92eab-d121-43f7-94d3-6cd8f0ddead8"),label);
  double[] xyz=[value.X,value.Y,value.Z];for(int i=0;i<3;i++)Wire(node,i,Number(label+" "+"XYZ"[i],xyz[i]),label+"."+"XYZ"[i]);return node.Params.Output[0];
 }
 internal IGH_Param Colour(string label,Vector4d value,bool trackQuantization=true)
 {
  int Byte(double v)=>(int)Math.Round(Math.Clamp(v,0,1)*255);
  var swatch=Add(new GH_ColourSwatch(),label);swatch.SwatchColour=Color.FromArgb(Byte(value.W),Byte(value.X),Byte(value.Y),Byte(value.Z));
  if(trackQuantization&&new[]{value.X,value.Y,value.Z,value.W}.Any(x=>Math.Abs(x*255-Math.Round(x*255))>1e-9))Notes.Add("RGB8 REPRESENTATION GAP: "+label+"; original "+FractDocument.FormatVector(value));
  return swatch;
 }
 internal IGH_Param Atom(string label,object value,IGH_Param? input=null)=>value switch
 {
  bool b=>Boolean(label,b),Enum e=>Choices(label,Enum.GetValues(e.GetType()).Cast<object>().Select(x=>(x.ToString()!,Convert.ToInt32(x,CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture))),Convert.ToInt32(e,CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)),
  int i=>Number(label,i,true),long i=>Number(label,i,true),double d=>Number(label,d),float d=>Number(label,d),string s when input?.Name.Contains("Path",StringComparison.OrdinalIgnoreCase)==true&&(!Uri.TryCreate(s,UriKind.Absolute,out var uri)||uri.IsFile)=>FilePath(label,s),string s=>Text(label,s),
  Vector4d v when input is Param_Colour=>Colour(label,v),Vector4d v=>Vector(label,v,input is Param_Point),
  _=>throw new NotSupportedException("No native control for "+label+": "+value.GetType().Name)
 };
 internal void SolveData()
 {
  // Only the newly-created data graph is evaluated. Render/job/source-document components are forbidden.
  var remaining=Document.Objects.ToList();var solved=new HashSet<Guid>();int pass=0;
  while(remaining.Count>0){bool progress=false;
   foreach(var obj in remaining.ToArray()){
    if(obj is GH_Component c){if(c.Params.Input.SelectMany(p=>p.Sources).Any(p=>!solved.Contains(p.Attributes.GetTopLevel.DocObject.InstanceGuid)))continue;
     if(c.Name.Contains("Preview",StringComparison.Ordinal)||c.Name.Contains("Capture",StringComparison.Ordinal)&&c is not CapturePresetSettings&&c is not CaptureCameraSettings||c.Name.StartsWith("Fract ",StringComparison.Ordinal))throw new InvalidOperationException("Not a pure data component: "+c.Name);
     int attempts=c is OfficialFormulaSourceComponent?4:1;
     for(int attempt=0;attempt<attempts;attempt++){
      if(attempt>0)foreach(var source in c.Params.Input.SelectMany(p=>p.Sources).OfType<GH_ValueList>()){source.ClearData();source.ExpireSolution(false);source.CollectData();source.ComputeData();}
      c.ClearData();c.ExpireSolution(false);c.CollectData();c.ComputeData();
      if(c.Params.Output[0].VolatileData.AllData(true).Any(g=>g is not null))break;
     }
     if(c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Count>0)throw new InvalidOperationException(c.Name+": "+string.Join("; ",c.RuntimeMessages(GH_RuntimeMessageLevel.Error))+"; sources "+string.Join(" / ",c.Params.Input.Take(2).Select(p=>p.Name+":"+p.SourceCount+" data="+string.Join(",",p.Sources.Select(s=>s.Name+":"+s.Phase+":"+s.VolatileDataCount+":"+s.Attributes.GetTopLevel.DocObject.Name)))));
     if(c is OfficialFormulaSourceComponent&&!c.Params.Output[0].VolatileData.AllData(true).Any(g=>g is not null))throw new InvalidOperationException("Official Source has no persisted Program: "+string.Join(" / ",c.Params.Input.Select(p=>p.Name+"="+string.Join(",",p.VolatileData.AllData(true)))));
    }else if(obj is IGH_Param p){p.ClearData();p.ExpireSolution(false);p.CollectData();p.ComputeData();}
    else throw new NotSupportedException("Unvalidated graph object: "+obj.Name);
    solved.Add(obj.InstanceGuid);remaining.Remove(obj);progress=true;
   }
   if(!progress||++pass>Document.ObjectCount+1)throw new InvalidOperationException("Unresolved graph dependencies.");
  }
 }
 internal byte[] Serialize()
 {
  var archive=new GH_Archive();if(!archive.AppendObject(Document,"Definition"))throw new InvalidOperationException("GH serialization failed.");return archive.Serialize_Binary();
 }
 internal void Layout()
 {
  // Keep each existing settings/formula component beside its editable native inputs.
  var assigned=new HashSet<Guid>();var blocks=new List<(IGH_DocumentObject Root,List<IGH_DocumentObject> Objects)>();
  foreach(var root in Document.Objects.OfType<GH_Component>().Where(c=>c.GetType().Assembly==typeof(FractGhGraph).Assembly||c.GetType().Assembly==typeof(Mandelhopper.Orbit.Grasshopper.RibbonCategories).Assembly)){
   var objects=new List<IGH_DocumentObject>();
   void Gather(IGH_DocumentObject obj){if(!assigned.Add(obj.InstanceGuid))return;objects.Add(obj);if(obj is GH_Component c)foreach(var source in c.Params.Input.SelectMany(p=>p.Sources)){var owner=source.Attributes.GetTopLevel.DocObject;if(owner is not GH_Component child||child.GetType().Namespace?.StartsWith("Mandelhopper",StringComparison.Ordinal)!=true)Gather(owner);}}
   Gather(root);blocks.Add((root,objects));
  }
  var loose=Document.Objects.Where(o=>!assigned.Contains(o.InstanceGuid)).ToArray();
  // 控制項只顯示參數名稱本身（例：Enabled，不是 Hybrid Slot / Enabled）；元件與群組的模組名稱不動
  foreach(var obj in Document.Objects){string full=obj.NickName;int dot=full.LastIndexOf('.');if(dot>=0)full=full[(dot+1)..];int slash=full.LastIndexOf(" / ",StringComparison.Ordinal);if(obj is not GH_Component&&slash>=0)full=full[(slash+3)..];obj.NickName=full;}
  // 0.3.77-beta.21：由左到右的資料流（上游公式在左、Preview 在最右）；每個 group 內控制項依輸入順序緊密排列，對齊元件的輸入針腳。
  const float GapX=36,GapY=6,BlockGapX=110,BlockGapY=44;
  var blockOf=new Dictionary<Guid,int>();for(int b=0;b<blocks.Count;b++)foreach(var obj in blocks[b].Objects)blockOf[obj.InstanceGuid]=b;
  IEnumerable<IGH_DocumentObject> Sources(IGH_DocumentObject obj)=>obj is GH_Component c?c.Params.Input.SelectMany(p=>p.Sources).Select(s=>s.Attributes.GetTopLevel.DocObject).Distinct():Enumerable.Empty<IGH_DocumentObject>();
  var size=new Dictionary<Guid,SizeF>();var local=new Dictionary<Guid,PointF>();var blockSize=new SizeF[blocks.Count];
  for(int b=0;b<blocks.Count;b++){
   var (root,objects)=blocks[b];var members=objects.Select(o=>o.InstanceGuid).ToHashSet();var depth=new Dictionary<Guid,int>();var top=new Dictionary<Guid,float>();float cursor=0;
   foreach(var obj in objects)size[obj.InstanceGuid]=Measure(obj);
   void Place(IGH_DocumentObject obj,int d){
    depth[obj.InstanceGuid]=d;var kids=Sources(obj).Where(k=>members.Contains(k.InstanceGuid)&&!depth.ContainsKey(k.InstanceGuid)).ToList();
    if(obj!=root&&kids.Count==0){top[obj.InstanceGuid]=cursor;cursor+=size[obj.InstanceGuid].Height+GapY;return;}
    float start=cursor;foreach(var k in kids)Place(k,d+1);
    top[obj.InstanceGuid]=kids.Count>0?top[kids[0].InstanceGuid]:start;
    if(obj!=root)cursor=Math.Max(cursor,top[obj.InstanceGuid]+size[obj.InstanceGuid].Height+GapY);
   }
   Place(root,0);foreach(var obj in objects.Where(o=>!depth.ContainsKey(o.InstanceGuid))){depth[obj.InstanceGuid]=1;top[obj.InstanceGuid]=cursor;cursor+=size[obj.InstanceGuid].Height+GapY;}
   int maxDepth=depth.Values.Max();var width=new float[maxDepth+1];foreach(var obj in objects){int d=depth[obj.InstanceGuid];width[d]=Math.Max(width[d],size[obj.InstanceGuid].Width);}
   var right=new float[maxDepth+1];float x=0;for(int d=maxDepth;d>=0;d--){right[d]=x+width[d];x=right[d]+GapX;}
   foreach(var obj in objects){int d=depth[obj.InstanceGuid];local[obj.InstanceGuid]=new PointF(right[d]-(d==0?width[0]:size[obj.InstanceGuid].Width),top[obj.InstanceGuid]);}
   blockSize[b]=new SizeF(right[0],Math.Max(cursor-GapY,top[root.InstanceGuid]+size[root.InstanceGuid].Height));
  }
  // 區塊層級：最下游（Preview／Capture Preset）為 0，往上游一層加 1。
  var consumers=Enumerable.Range(0,blocks.Count).Select(_=>new List<(int Block,int Input)>()).ToArray();
  for(int b=0;b<blocks.Count;b++)if(blocks[b].Root is GH_Component c)for(int i=0;i<c.Params.Input.Count;i++)foreach(var s in c.Params.Input[i].Sources)if(blockOf.TryGetValue(s.Attributes.GetTopLevel.DocObject.InstanceGuid,out int from)&&from!=b&&!consumers[from].Contains((b,i)))consumers[from].Add((b,i));
  var level=new int?[blocks.Count];
  int Level(int b,int guard){if(level[b] is int known)return known;if(guard>blocks.Count)return 0;int l=consumers[b].Count==0?0:consumers[b].Max(x=>Level(x.Block,guard+1))+1;level[b]=l;return l;}
  for(int b=0;b<blocks.Count;b++)Level(b,0);
  var origin=new PointF[blocks.Count];var placed=new bool[blocks.Count];float columnRight=0;
  for(int l=0;l<=level.Max();l++){
   var members=Enumerable.Range(0,blocks.Count).Where(b=>level[b]==l).ToList();if(members.Count==0)continue;
   float Desired(int b)=>consumers[b].Where(x=>placed[x.Block]).Select(x=>origin[x.Block].Y+x.Input*20f).DefaultIfEmpty(float.MaxValue).Min();
   members=members.OrderBy(Desired).ThenBy(b=>b).ToList();
   float columnWidth=members.Max(b=>blockSize[b].Width),y=0;
   foreach(int b in members){float want=Desired(b);if(want!=float.MaxValue)y=Math.Max(y,want);origin[b]=new PointF(columnRight-blockSize[b].Width,y);placed[b]=true;y+=blockSize[b].Height+BlockGapY;}
   columnRight-=columnWidth+BlockGapX;
  }
  for(int b=0;b<blocks.Count;b++){
   foreach(var obj in blocks[b].Objects){var p=local[obj.InstanceGuid];MoveTo(obj,origin[b].X+p.X,origin[b].Y+p.Y);}
   var group=new GH_Group{NickName=blocks[b].Root.NickName,Colour=Color.FromArgb(255,215,228,237)};group.CreateAttributes();Document.AddObject(group,false);foreach(var obj in blocks[b].Objects)group.AddObject(obj.InstanceGuid);
  }
  // 沒接到任何元件的物件（來源說明 Panel）放在最左上方。
  float looseY=-40;foreach(var obj in loose){var s=Measure(obj);looseY-=s.Height+GapY;MoveTo(obj,columnRight+BlockGapX,looseY);}
 }
 static SizeF Measure(IGH_DocumentObject obj)
 {
  if(obj is GH_Panel panel){float h=Math.Clamp(16+14*panel.UserText.Split('\n').Length,40,420);panel.Attributes.Bounds=new RectangleF(panel.Attributes.Pivot,new SizeF(panel.UserText.Contains('\n')?520:220,h));return panel.Attributes.Bounds.Size;}
  obj.Attributes.ExpireLayout();obj.Attributes.PerformLayout();return obj.Attributes.Bounds.Size;
 }
 static void MoveTo(IGH_DocumentObject obj,float x,float y)
 {
  if(obj is GH_Panel panel){var s=panel.Attributes.Bounds.Size;panel.Attributes.Pivot=new PointF(x,y);panel.Attributes.Bounds=new RectangleF(x,y,s.Width,s.Height);return;}
  var a=obj.Attributes;a.Pivot=new PointF(x,y);a.ExpireLayout();a.PerformLayout();float dx=a.Bounds.X-x,dy=a.Bounds.Y-y;a.Pivot=new PointF(x-dx,y-dy);a.ExpireLayout();a.PerformLayout();
 }
 public void Dispose()=>Document.Dispose();
}
