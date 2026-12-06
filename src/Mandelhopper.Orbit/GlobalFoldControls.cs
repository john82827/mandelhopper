// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Globalization;
namespace Mandelhopper.Orbit;
/// <summary>Official basic_foldings.cl, before slot weighting and formula dispatch.</summary>
public sealed record GlobalFoldControls(bool Box=false,double Limit=1,double Value=2,bool Sphere=false,double Inner=.5,double Outer=1){
 public bool Active=>Box||Sphere;
 public void Validate(){if(new[]{Limit,Value,Inner,Outer}.Any(v=>!double.IsFinite(v)||!float.IsFinite((float)v))||Box&&Limit<0||Sphere&&(Inner<=0||Outer<Inner||(float)Inner*(float)Inner<=0||!float.IsFinite((float)Outer*(float)Outer)||!float.IsFinite(((float)Outer*(float)Outer)/((float)Inner*(float)Inner))))throw new ArgumentException("Global folds need finite FLOAT32 values, nonnegative box limit and positive sphere radii with Outer >= Inner.");}
 internal static string Code(string box,string limit,string value,string sphere,string inner,string outer,string de,string color)=>
 "if("+box+"){for(int ga=0;ga<3;ga++){if(z[ga]>"+limit+"){z[ga]="+value+"-z[ga];"+color+"*=0.9f;}else if(z[ga]<-"+limit+"){z[ga]=-"+value+"-z[ga];"+color+"*=0.9f;}}}"+
 "if("+sphere+"){float gr=dot(z,z),ginner="+inner+"*"+inner+",gouter="+outer+"*"+outer+";if(gr<ginner){float gf=gouter/ginner;z*=gf;"+de+"*=gf;"+color+"*=0.9f;}else if(gr<gouter){float gf=gouter/gr;z*=gf;"+de+"*=gf;"+color+"*=0.9f;}}";
 public string Emit(){Validate();if(!Active)return "";string F(double x)=>"("+x.ToString("0.0################E+0",CultureInfo.InvariantCulture)+"f)";return Code(Box?"1":"0",F(Limit),F(Value),Sphere?"1":"0",F(Inner),F(Outer),"de","color");}
 public static string PackedCode=>Code("p[6]!=0.0f","p[7]","p[8]","p[9]!=0.0f","p[10]","p[11]","(*de)","(*color)");
}
