using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

/// <summary>Context-aware text choices; all mutations are deferred while the GH document solves.</summary>
internal static class FractValueListBinder
{
    sealed class State { public string? Context; }
    sealed record Update(IGH_Param Input,FractParameterChoice[] Choices,string Preferred,string Context);
    sealed class Pending { public readonly Dictionary<GH_ValueList,Update> Updates=new();public bool Scheduled; }
    static readonly ConditionalWeakTable<GH_ValueList,State> States=new();
    static readonly ConditionalWeakTable<GH_Document,Pending> Documents=new();
    // GH expressions use doubled quotes, while backslashes and Unicode remain literal.
    static string Expression(string value)=>"\""+value.Replace("\"","\"\"")+"\"";

    static bool Matches(GH_ValueList list,Update update)=>States.GetValue(list,_=>new()).Context==update.Context
        &&FractSearchListAttributes.Expected(list)
        &&list.ListMode==GH_ValueListMode.DropDown&&list.ListItems.Count(x=>x.Selected)==(update.Choices.Length==0?0:1)
        &&list.ListItems.Select(x=>(x.Name,x.Expression)).SequenceEqual(update.Choices.Select(x=>(x.Name,Expression(x.Value))));

    public static bool Populate(IGH_Param input,FractParameterChoice[] choices,string preferred,string context)
    {
        bool changed=false;
        foreach(var list in input.Sources.OfType<GH_ValueList>())
        {
            var update=new Update(input,choices,preferred,context);
            if(Matches(list,update))continue;
            changed=true;
            var doc=list.OnPingDocument();
            if(doc is null||doc.SolutionState!=GH_ProcessStep.Process){Apply(list,update);continue;}
            var pending=Documents.GetValue(doc,_=>new());
            lock(pending)
            {
                pending.Updates[list]=update;
                if(pending.Scheduled)continue;
                pending.Scheduled=true;
            }
            doc.ScheduleSolution(1,_=>
            {
                KeyValuePair<GH_ValueList,Update>[] updates;
                lock(pending){updates=pending.Updates.ToArray();pending.Updates.Clear();pending.Scheduled=false;}
                foreach(var item in updates)if(item.Value.Input.Sources.Contains(item.Key))Apply(item.Key,item.Value);
            });
        }
        return changed;
    }

    static void Apply(GH_ValueList list,Update update)
    {
        if(Matches(list,update))return;
        var state=States.GetValue(list,_=>new());
        string? selected=state.Context is null||state.Context==update.Context?list.ListItems.FirstOrDefault(x=>x.Selected)?.Expression:null;
        string preferred=Expression(update.Preferred);
        list.ListMode=GH_ValueListMode.DropDown;
        list.ListItems.Clear();
        foreach(var choice in update.Choices)list.ListItems.Add(new(choice.Name,Expression(choice.Value)));
        var chosen=list.ListItems.FirstOrDefault(x=>x.Expression==selected)
            ??list.ListItems.FirstOrDefault(x=>x.Expression==preferred)??list.ListItems.FirstOrDefault();
        if(chosen is not null)chosen.Selected=true;
        state.Context=update.Context;
        FractSearchListAttributes.Attach(list,update.Context);
        list.ExpireSolution(false);
    }
}
