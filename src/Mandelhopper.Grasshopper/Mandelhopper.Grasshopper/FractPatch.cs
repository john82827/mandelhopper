using System;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class FractPatch : FractTool
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public FractPatch():base("Fract Patch","Fract Patch","Edit one official parameter in memory. S/K/V Value Lists populate contextually; guidance includes official defaults and current document values. Editing metadata does not imply native renderer support."){}
    public override Guid ComponentGuid=>new("b1367a01-871d-4f5c-a177-4e2ba1360004");
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddParameter(new FractParameter(),"Document","D","Original document.",GH_ParamAccess.item);p[0].Optional=true;
        p.AddTextParameter("Section","S","main_parameters or fractal_1..9. Connect a Value List for all supported parameter sections.",GH_ParamAccess.item,"main_parameters");p[1].Optional=true;
        p.AddTextParameter("Key","K","Official key or an existing original key. Value List follows S, including declared defaults absent from the file.",GH_ParamAccess.item,"N");p[2].Optional=true;
        p.AddTextParameter("Value","V","New official value. Value List shows Boolean/discrete modes, or one current reference value for continuous parameters; see Info/Options.",GH_ParamAccess.item,"250");p[3].Optional=true;
        p.AddBooleanParameter("Clear Expression","CX","Remove this parameter's expression; never evaluate it.",GH_ParamAccess.item,false);
        p.AddBooleanParameter("Enabled","E","False passes through unchanged. Menus and guidance remain available.",GH_ParamAccess.item,false);
    }
    public override bool Read(GH_IO.Serialization.GH_IReader reader){bool ok=base.Read(reader);if(Params.Input.Count>3)for(int i=1;i<=3;i++)Params.Input[i].Optional=true;return ok;}
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new FractParameter(),"Document","D","Patched immutable document; source file unchanged.",GH_ParamAccess.item);
        p.AddTextParameter("Info","I","Official default, current document value, format, range and caveats.",GH_ParamAccess.list);
        p.AddTextParameter("Type","T","integer / float / boolean / enum / vector3 / vector4 / color / string / unresolved.",GH_ParamAccess.item);
        p.AddTextParameter("Range","R","Official declared bounds or discrete choice count; not a suggested performance setting.",GH_ParamAccess.item);
        p.AddTextParameter("Default","Def","Pinned Mandelbulber 2.34 default; unresolved defaults explicitly labelled.",GH_ParamAccess.item);
        p.AddTextParameter("Current","C","Value in the input document, or official default if absent. Not the pending V edit.",GH_ParamAccess.item);
        p.AddTextParameter("Options","O","Discrete official values and names. Empty for continuous/text values.",GH_ParamAccess.list);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        if(!Document(da,out var document))return;
        da.SetData(0,new FractGoo(document));
        string section="main_parameters",key="N",value="250";bool clear=false,enabled=false;
        bool hasSection=da.GetData(1,ref section);
        if(FractValueListBinder.Populate(Params.Input[1],FractPatchMetadata.Sections.Select(x=>new FractParameterChoice(x,x)).ToArray(),section,"sections"))return;
        if(!hasSection)return;
        bool hasKey=da.GetData(2,ref key);
        var keys=FractPatchMetadata.Keys(document,section);
        string preferred=keys.Contains(key)?key:keys.Contains("power")?"power":keys.Contains("N")?"N":keys.FirstOrDefault()??"";
        if(FractValueListBinder.Populate(Params.Input[2],keys.Select(x=>new FractParameterChoice(x,x)).ToArray(),preferred,"keys/"+section))return;
        if(!hasKey)return;
        var info=FractPatchMetadata.Describe(document,section,key);
        da.SetData(2,info.Type);da.SetData(3,info.Range);
        da.SetData(4,info.Default??"No resolved official default.");
        da.SetData(5,info.Current??"Not present; no resolved default.");
        da.SetDataList(6,info.Choices.Select(x=>x.Value+" = "+x.Name));
        da.SetDataList(1,new[]{section+"/"+key,"Type: "+info.Type,"Format: "+info.Format,info.Range,
            "Official default (2.34): "+(info.Default??"unresolved"),
            "Current document value: "+(info.Current??"unavailable")+(info.PresentInDocument?" (stored)":" (default; not stored)")}.Concat(info.Notes));
        var choices=info.Choices.Length>0?info.Choices:new[]{new FractParameterChoice("Current/reference value — use Panel or Slider",info.PreferredValue)};
        if(info.Choices.Length>0&&!choices.Any(x=>x.Value==info.PreferredValue)&&!string.IsNullOrEmpty(info.PreferredValue))
            choices=choices.Append(new FractParameterChoice("Current value (not in declared choices)",info.PreferredValue)).ToArray();
        if(FractValueListBinder.Populate(Params.Input[3],choices,info.PreferredValue,"value/"+section+"/"+key+"/"+info.Current))return;
        if(!da.GetData(3,ref value)||!da.GetData(4,ref clear)||!da.GetData(5,ref enabled))return;
        try{if(enabled)da.SetData(0,new FractGoo(document.Set(section,key,value,clear)));}
        catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}
    }
}
