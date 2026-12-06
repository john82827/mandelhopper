// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
internal static class NineHybridShaderSource{
 public static string Build(string source,OrbitProgram? fixedProgram=null,int fixedIterations=0){string One(string from,string to){int at=source.IndexOf(from,StringComparison.Ordinal);if(at<0||source.IndexOf(from,at+from.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Nine-slot shader anchor drift: "+from);source=source[..at]+to+source[(at+from.Length)..];return source;}
 One("int hybridSlot,hybridCounter,hybridSelected;","int hybridSlot,hybridCounter,hybridSelected;"+NineHybridCode.StateFields);
 const string vars="float orbit_r=length(z);int repeat_i=0,repeat_active=1,repeat_start=-1,repeat_count=0;";
 string staticBranch="";
 if(fixedProgram is not null){string emitted=NineHybridCode.Emit(fixedProgram,fixedIterations);emitted=Regex.Replace(emitted,@"\bde\b","nine_de");emitted=Regex.Replace(emitted,@"\bcolor\b","nine_color");staticBranch="if(g[(int)g[k+1]]==253){float nine_de=*de,nine_color=*color;float4 const_c=cv;"+emitted+"*de=nine_de;*color=nine_color;return z;}";}
 One(vars,staticBranch+vars+"float4 nine_base_cv=cv,nine_old_z=z;float nine_old_de=*de,nine_old_color=*color,nine_weight=1;int nine_active=-1;");
 const string loop="int slot_active=1;for(int n=0;n<count;n++){__constant float *p=g+base+n*32;int op=(int)p[0];";
 string schedule=NineHybridCode.Scheduler("__constant float*d=g+base+(1+ns)*32;int ne=(int)d[5],nr=(int)d[6],nb=(int)d[7],nt=(int)d[8];","(int)p[4]");
 string controller="if(op==253){"+schedule+"if(state->nineSelected<0){z=(float4)(1.0e10f);state->dist=10;state->customDistance=1;}continue;}if(op==254)continue;"+
 "if(op==255){int q=(int)p[4];__constant float*d=g+base+(1+q)*32;slot_active=state->nineSelected==q&&d[9]>0;nine_active=slot_active?q:-1;if(!slot_active){n=(int)p[5];continue;}if(slot_active){nine_old_z=z;nine_old_de=*de;nine_old_color=*color;nine_weight=d[9];cv=(d[10]!=0?vload4(0,d+11):nine_base_cv)*vload4(0,d+15);state->hybridSlot=state->nineInnerSlot[q];state->hybridCounter=state->nineInnerCounter[q];state->hybridSelected=state->nineInnerSelected[q];orbit_r=length(z);}continue;}"+
 "if(op==256){if(nine_active>=0){"+NineHybridCode.Blend.Replace("de=de", "*de=(*de)").Replace("color=color", "*color=(*color)")+"state->nineInnerSlot[nine_active]=state->hybridSlot;state->nineInnerCounter[nine_active]=state->hybridCounter;state->nineInnerSelected[nine_active]=state->hybridSelected;}nine_active=-1;cv=nine_base_cv;slot_active=1;continue;}if((int)g[base]==253&&nine_active<0)continue;";
 One(loop,loop+controller);
 source=source.Replace("((int)p[0]==38||", "(((int)p[0]==253&&p[5]!=0)||(int)p[0]==38||",StringComparison.Ordinal);
 const string numerator="((g[(int)g[k+1]]==234||g[(int)g[k+1]]==242)&&g[k+3]==0?r:0.5f*r*log(r))";
 source=source.Replace(numerator,"(g[(int)g[k+1]]==253?(g[k+3]==1?0.5f*r*log(r):g[k+3]==2?fmax(r-2.0f,0.0f):r):"+numerator+")",StringComparison.Ordinal);
 source=source.Replace("(g[(int)g[k+1]]==234&&g[(int)g[k+1]+17]!=0)","((g[(int)g[k+1]]==253&&g[(int)g[k+1]+5]!=0)||(g[(int)g[k+1]]==234&&g[(int)g[k+1]+17]!=0))",StringComparison.Ordinal);
 source=source.Replace("if(g[(int)g[k+1]]==234&&any(isnan(z)))", "if((g[(int)g[k+1]]==253||g[(int)g[k+1]]==234)&&any(isnan(z)))",StringComparison.Ordinal);
 return source;
 }
}
