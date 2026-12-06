// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Runtime.CompilerServices;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
namespace Mandelhopper.Orbit.Grasshopper;

// GH must never expire a connected Value List while its document is solving.
public static class ValueListChoices
{
 sealed class PendingUpdates
 {
  public readonly Dictionary<GH_ValueList,(IGH_Param Input,(string Name,string Expression)[] Wanted,int? Fallback)> Lists=new();
  public bool Scheduled;
 }
 static readonly ConditionalWeakTable<GH_Document,PendingUpdates> Pending=new();
 public static void Populate(IGH_Param input,IReadOnlyList<(string Name,int Value)> choices,int? fallback=null,Func<GH_ValueList,bool>? shouldRefresh=null)
 {
  var wanted=choices.Select(x=>(x.Name,Expression:x.Value.ToString(CultureInfo.InvariantCulture))).ToArray();
  foreach(var list in input.Sources.OfType<GH_ValueList>())
  {
   // Older native Fractal Clusters stored an expanding copy of the global
   // profile menu. Their preset number is fixed, so adding new formulas must
   // not schedule 25 nested Cluster solutions just to append menu labels.
   if(input.Name=="Profile"&&list.NickName=="Official Profile"&&list.ListItems.Count>0&&
      list.ListItems.Select((item,index)=>int.TryParse(item.Expression,NumberStyles.Integer,CultureInfo.InvariantCulture,out int value)&&value==index).All(x=>x)&&
      list.ListItems.Any(x=>x.Selected))continue;
   if(shouldRefresh is not null&&!shouldRefresh(list))continue;
   if(AlreadyMatches(list,wanted))continue;
   var document=list.OnPingDocument();
   if(document is null)Apply(list,wanted,fallback);
   else Queue(document,list,input,wanted,fallback);
  }
 }
 static void Queue(GH_Document document,GH_ValueList list,IGH_Param input,(string Name,string Expression)[] wanted,int? fallback)
 {
  var pending=Pending.GetValue(document,_=>new PendingUpdates());
  lock(pending)
  {
   pending.Lists[list]=(input,wanted,fallback);
   if(pending.Scheduled)return;
   pending.Scheduled=true;
  }
  // One document solution updates every stale list before any downstream component recomputes.
  document.ScheduleSolution(1,_=>
  {
   KeyValuePair<GH_ValueList,(IGH_Param Input,(string Name,string Expression)[] Wanted,int? Fallback)>[] updates;
   lock(pending)
   {
    updates=pending.Lists.ToArray();
    pending.Lists.Clear();
    pending.Scheduled=false;
   }
   foreach(var update in updates)
    if(update.Value.Input.Sources.Contains(update.Key))Apply(update.Key,update.Value.Wanted,update.Value.Fallback);
  });
 }
 static bool AlreadyMatches(GH_ValueList list,(string Name,string Expression)[] wanted)=>list.ListItems.Select(x=>(x.Name,x.Expression)).SequenceEqual(wanted);
 static void Apply(GH_ValueList list,(string Name,string Expression)[] wanted,int? fallback)
 {
  if(AlreadyMatches(list,wanted))return;
  var selected=list.ListItems.Where(x=>x.Selected).Select(x=>x.Expression).ToHashSet(StringComparer.Ordinal);
  list.ListItems.Clear();
  foreach(var item in wanted)list.ListItems.Add(new GH_ValueListItem(item.Name,item.Expression){Selected=selected.Contains(item.Expression)});
  if(!list.ListItems.Any(x=>x.Selected)&&wanted.Length>0)
  {
   string preferred=(fallback??wanted[0].ExpressionAsInt()).ToString(CultureInfo.InvariantCulture);
   var chosen=list.ListItems.FirstOrDefault(x=>x.Expression==preferred)??list.ListItems[0];
   chosen.Selected=true;
  }
  if(!selected.SetEquals(list.ListItems.Where(x=>x.Selected).Select(x=>x.Expression)))list.ExpireSolution(false);
 }
 static int ExpressionAsInt(this (string Name,string Expression) item)=>int.Parse(item.Expression,CultureInfo.InvariantCulture);
}
