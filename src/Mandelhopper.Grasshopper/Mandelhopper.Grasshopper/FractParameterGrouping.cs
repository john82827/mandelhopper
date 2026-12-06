using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mandelhopper.Grasshopper;

internal static class FractParameterGrouping
{
    sealed record Data(Dictionary<string,Dictionary<string,string[][]>> Groups);
    static readonly Data Source=Load();
    static Data Load()
    {
        using var stream=typeof(FractParameterGrouping).Assembly.GetManifestResourceStream("Mandelhopper.Mandelbulber234ParameterGroups.json")
            ??throw new InvalidOperationException("Missing official parameter UI groups.");
        return JsonSerializer.Deserialize<Data>(stream,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
    }
    static string[] Common(string group,string key)
    {
        if(!Source.Groups.TryGetValue(group,out var keys)||!keys.TryGetValue(key,out var paths)||paths.Length==0)return ["Other parameters"];
        int length=paths.Min(x=>x.Length),common=0;
        for(;common<length&&paths.All(x=>x[common]==paths[0][common]);common++){}
        return common==0?["Shared settings"]:paths[0].Take(common).ToArray();
    }
    internal static string[] Path(string? section,string key)
    {
        if(section is null)return Array.Empty<string>();
        if(section=="main_parameters")
        {
            var material=Regex.Match(key,"^(mat[1-9][0-9]*)_(.+)$");
            if(material.Success)return new[]{"Materials",material.Groups[1].Value}.Concat(Common("material",material.Groups[2].Value).Where(x=>x!="Materials")).ToArray();
            var light=Regex.Match(key,"^(light[1-9][0-9]*)_(.+)$");
            if(light.Success)return new[]{"Lights",light.Groups[1].Value}.Concat(Common("light",light.Groups[2].Value).Where(x=>x!="Lights")).ToArray();
            var primitive=Regex.Match(key,"^primitive_([a-zA-Z0-9]+)_([0-9]+)_");
            if(primitive.Success)return ["Primitives",primitive.Groups[1].Value+" #"+primitive.Groups[2].Value];
            return Common("main",key);
        }
        return Regex.IsMatch(section,"^fractal_[1-9]$")?Common("fractal",key):["Other parameters"];
    }
}
