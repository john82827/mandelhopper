// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class HybridColorShaderSource
{
 internal const string Formula="return fmin(colorMin,100.0f)*1000.0f*c[es+1]+aux.color*100.0f*c[es+2]+fmin(aux.r/fabs(aux.DE),20.0f)*5000.0f*c[es+3];";
 internal static string Build(string source){const string anchor="int es=cs+76;if(c[es]<=0.0f){";if(!source.Contains(anchor,StringComparison.Ordinal))throw new InvalidOperationException("Hybrid color source anchor missing");return source.Replace(anchor,"int es=cs+76;if(c[es]<0.0f&&formulaType==5&&g[(int)g[programK+1]]==253){"+Formula+"}if(c[es]<=0.0f){",StringComparison.Ordinal);}
}
public sealed partial class OpenClMandelbulb
{
 readonly bool hybridColorProgram;OpenClMandelbulb? hybridColorEngine;string? hybridColorKey;
 static bool Weighted(ExtraColoringControls e)=>!e.Enabled&&e.HybridWeights is not null;
 static bool WantsHybridColor(ColoringControls? coloring,MaterialControls? material)=>coloring is{} c&&Weighted(c.Extra)||material?.EffectiveGradientLayers.Any(g=>g.Enabled&&Weighted(g.EffectiveExtra))==true||material?.SceneMaterials?.Entries.Any(e=>e.Coloring is{} ec&&Weighted(ec.Extra))==true;
 OpenClMandelbulb GetHybridColorEngine(int[] ids,bool exit,bool transmission,bool gi,bool visible){string key=string.Join(',',ids)+"/"+exit+"/"+transmission+"/"+gi+"/"+visible;if(hybridColorEngine is not null&&key!=hybridColorKey){hybridColorEngine.Dispose();hybridColorEngine=null;}hybridColorKey=key;return hybridColorEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmission,gi,true,null,0,ids.Length>0?ids:null,exit,visible,true));}
}
