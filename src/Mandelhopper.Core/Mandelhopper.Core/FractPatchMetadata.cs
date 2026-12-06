using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Mandelhopper.Core;

public sealed record FractPatchParameterInfo(string Type,string Format,string Range,string? Default,string? Current,
    bool PresentInDocument,string Expression,FractParameterChoice[] Choices,string[] Notes)
{
    public string PreferredValue
    {
        get
        {
            string value=Current??Default??"";
            var direct=Choices.FirstOrDefault(x=>x.Value==value);
            if(direct is not null)return direct.Value;
            if(Type=="boolean"&&bool.TryParse(value,out bool boolean))return boolean?"true":"false";
            if(Type=="enum"&&int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out int index)&&index>=0&&index<Choices.Length)return Choices[index].Value;
            return value;
        }
    }
}

/// <summary>Official declaration metadata for editing, independent of native renderer adapter coverage.</summary>
public static class FractPatchMetadata
{
    public static string[] Sections=>new[]{"main_parameters"}.Concat(Enumerable.Range(1,9).Select(i=>"fractal_"+i)).ToArray();

    public static string[] Keys(FractDocument document,string section)
    {
        var keys=new HashSet<string>(document.Entries.Where(x=>x.Section==section).Select(x=>x.Key),StringComparer.Ordinal);
        if(section=="main_parameters")
        {
            keys.UnionWith(FractSchema.GroupKeys("main"));
            void Indexed(string pattern,string group,string fallback)
            {
                var prefixes=document.Entries.Where(x=>x.Section==section).Select(x=>Regex.Match(x.Key,pattern))
                    .Where(x=>x.Success).Select(x=>x.Groups[1].Value).Append(fallback).Distinct(StringComparer.Ordinal).ToArray();
                foreach(string prefix in prefixes)foreach(string key in FractSchema.GroupKeys(group))keys.Add(prefix+key);
            }
            Indexed("^(mat[1-9][0-9]*_)","material","mat1_");
            Indexed("^(light[1-9][0-9]*_)","light","light1_");
            foreach(var primitive in document.Entries.Where(x=>x.Section==section).Select(x=>Regex.Match(x.Key,"^(primitive_([a-zA-Z0-9]+)_[0-9]+_)" )).Where(x=>x.Success).DistinctBy(x=>x.Groups[1].Value))
                foreach(string key in FractSchema.PrimitiveKeys(primitive.Groups[2].Value))keys.Add(primitive.Groups[1].Value+key);
        }
        else if(Regex.IsMatch(section,"^fractal_[1-9]$"))keys.UnionWith(FractSchema.GroupKeys("fractal"));
        return keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }

    public static FractPatchParameterInfo Describe(FractDocument document,string section,string key)
    {
        var spec=FractSchema.EditingSpec(section,key);
        var entry=document.Find(section,key);
        string type=spec?.ValueType??spec?.Kind??"unknown";
        string format=type switch
        {
            "integer"=>"Integer: e.g. 40, no fractional part.",
            "float" or "number"=>"Floating point: e.g. 0.25 or 1e-6; decimal point format.",
            "boolean"=>"Boolean: true or false.",
            "enum"=>"Discrete mode: use a value from Options; the list writes the official mode value.",
            "vector3"=>"3 floating-point components separated by spaces: 0 0 0.",
            "vector4"=>"4 floating-point components separated by spaces: 0 0 0 0.",
            "color"=>"3 hexadecimal 16-bit components, 0000..ffff, separated by spaces: ffff 8000 0000.",
            "string"=>"Single-line text; no newline, semicolon or null character.",
            _=>"No resolved official type; original text is retained. Consult the pinned declaration."
        };
        var choices=spec?.Choices??Array.Empty<FractParameterChoice>();
        if(type=="boolean")choices=[new("False","false"),new("True","true")];
        if(section=="main_parameters"&&Regex.IsMatch(key,"^formula_[1-9]$"))choices=FractSchema.FormulaChoices();
        if(choices.Length==0&&type=="integer"&&long.TryParse(spec?.Minimum,out long min)&&long.TryParse(spec?.Maximum,out long max)&&max>=min&&(decimal)max-min<32)
            choices=Enumerable.Range(0,(int)(max-min+1)).Select(i=>(min+i).ToString(CultureInfo.InvariantCulture)).Select(x=>new FractParameterChoice(x,x)).ToArray();
        string range=spec is {Minimum:not null,Maximum:not null}
            ?$"Official declared range: [{spec.MinimumCpp??spec.Minimum}, {spec.MaximumCpp??spec.Maximum}]"
            :spec is not null&&(spec.MinimumCpp is not null||spec.MaximumCpp is not null)
                ?$"Official bound expressions (not fully resolved): {spec.MinimumCpp??"unspecified"} .. {spec.MaximumCpp??"unspecified"}"
                :choices.Length>0?$"Discrete choices: {choices.Length}; see Options.":"No explicit range in the pinned official declaration.";
        var notes=new List<string>{"Official defaults/schema: Mandelbulber 2.34. Declared limits are not rendering performance recommendations.",
            "Official editing choices do not imply that the native Fract Scene converter supports every option."};
        if(entry is null)notes.Add(spec?.Default is not null?"Not stored in this document; current value uses the official default.":"Not stored in this document; no resolved default is available.");
        if(!string.IsNullOrWhiteSpace(entry?.Script))notes.Add("This parameter has a retained expression; CX removes it. Expressions are not executed here.");
        if(choices.Length==0)notes.Add("Continuous/text parameter: use a Slider or Panel. An attached Value List shows one reference value, not discrete modes.");
        return new(type,format,range,spec?.Default,entry?.Value??spec?.Default,entry is not null,entry?.Script??"",choices,notes.ToArray());
    }
}
