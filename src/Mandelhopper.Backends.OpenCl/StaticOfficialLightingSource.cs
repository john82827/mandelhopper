// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Text;using Mandelhopper.Core;using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 static OrbitProgram? StaticLightingProgram(FieldGraph field)=>field.Root is OrbitProgramFieldNode n&&NineHybridCode.IsNine(n.Program)&&n.Program.Steps.All(s=>s is NineHybridHeaderStep or NineHybridDescriptorStep or NineHybridBeginStep or NineHybridEndStep or OfficialKernelStep or CPixelStep)?n.Program:null;
 static string StaticLightingShape(OrbitProgram? p)=>p is null?"generic":string.Join(',',p.Steps.Select(s=>s switch{OfficialKernelStep o=>"F"+o.FormulaId,NineHybridBeginStep b=>"B"+b.Slot,NineHybridEndStep=>"E",CPixelStep=>"C",NineHybridHeaderStep=>"H",NineHybridDescriptorStep=>"D",_=>throw new ArgumentException("Unvalidated static official operation.")}));
 static string StaticOfficialLightingSource(string source,OrbitProgram program){
  // Only opcode identity and structural indices are compiled. Numeric controls,
  // gates, scheduling, slot weight/Julia settings and full sFractal stay in buffers.
  var b=new StringBuilder("int base=(int)g[k+1];float4 nine_base_cv=cv;");
  b.Append("{__global const float*p=g+base;").Append(NineHybridCode.Scheduler("__global const float*d=g+base+(1+ns)*32;int ne=(int)d[5],nr=(int)d[6],nb=(int)d[7],nt=(int)d[8];","(int)p[4]")).Append("if(state->nineSelected<0){z=(float4)(1e10f);state->dist=10;state->customDistance=1;}");
  // Spatial controls must expand the shared evaluator BEFORE specialization.
  // Re-emit its pre-slot folds here when replacing that evaluator; otherwise
  // a fixed-shape program would silently discard the validated fold stage.
  if(source.Contains("float3 mh_repeat_seed(",StringComparison.Ordinal)){
   if(!source.Contains(GlobalFoldControls.PackedCode,StringComparison.Ordinal))throw new InvalidOperationException("Spatial folding contract missing before static specialization.");
   b.Append("if(state->nineSelected>=0){").Append(GlobalFoldControls.PackedCode).Append("}");
  }
  b.Append("}");
  bool active=false;
  for(int n=10;n<program.Steps.Count;n++){
   var step=program.Steps[n];
   if(step is NineHybridBeginStep begin){if(active)throw new ArgumentException("Nested static slot.");b.Append("{__global const float*d=g+base+").Append((1+begin.Slot)*32).Append(";if(state->nineSelected==").Append(begin.Slot).Append("&&d[9]>0){float4 nine_old_z=z;float nine_old_de=*de,nine_old_color=*color,nine_weight=d[9];cv=(d[10]!=0?vload4(0,d+11):nine_base_cv)*vload4(0,d+15);");active=true;}
   else if(step is NineHybridEndStep){if(!active)throw new ArgumentException("Unmatched static slot.");b.Append(NineHybridCode.Blend.Replace("de=de","*de=(*de)").Replace("color=color","*color=(*color)")).Append("}}cv=nine_base_cv;");active=false;}
   else{if(!active)throw new ArgumentException("Static operation outside slot.");b.Append("{__global const float*p=g+base+").Append(n*32).Append(";if(p[1]!=0&&i>=p[2]&&i<p[3]){");if(step is OfficialKernelStep official)b.Append("z=mh_official_payload_step(z,g,k,").Append(n).Append(",i,de,color,cv,state,").Append(official.FormulaId).Append(");");else if(step is CPixelStep)b.Append("z+=cv*vload4(0,p+4);");else throw new ArgumentException("Unsupported static official operation.");b.Append("}}");}
  }
  if(active)throw new ArgumentException("Unclosed static slot.");b.Append("return z;");
  source=ReplaceOfficialBody(source,"__attribute__((noinline)) float4 mh_orbit_step(",b.ToString());
  int start=source.IndexOf("float4 mh_official_payload_step(",StringComparison.Ordinal);if(start<0)throw new InvalidOperationException("Static payload signature drift.");int brace=source.IndexOf('{',start),close=source.LastIndexOf(')',brace);source=source[..close]+",int formulaId"+source[close..];
  const string dispatch="z=mhoc_dispatch(z,(int)p[4],f,&state->officialAux);";if(!source.Contains(dispatch,StringComparison.Ordinal))throw new InvalidOperationException("Static official dispatch drift.");return source.Replace(dispatch,"z=mhoc_dispatch(z,formulaId,f,&state->officialAux);",StringComparison.Ordinal);
 }
}
