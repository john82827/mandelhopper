// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using Mandelhopper.Orbit;
using Mandelhopper.Orbit.Grasshopper;
using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;

// 02 Clusters（FormulaHybridClusterBuilder）建構 Cluster 內部文件用的小工具。
// 舊的單一公式 Cluster 工廠與原子 Step 元件已在 0.3.77-beta.20 移除（改用原版公式元件）。
public static class OrbitFieldClusterFactory
{
 internal sealed class ClusterConstruction:IDisposable
 {
  public GH_Document Document {get;}=new(){Enabled=false};private bool retained;
  public void Retain()=>retained=true;
  public void Dispose(){if(!retained)Document.Dispose();}
  public void Add(IGH_DocumentObject obj,int x,int y){obj.CreateAttributes();obj.Attributes.Pivot=new PointF(x,y);Document.AddObject(obj,false);}
  public IGH_Param Integer(string name,int value,int x,int y){var p=new Param_Integer{NickName=name};p.SetPersistentData(new GH_Integer(value));Add(p,x,y);return p;}
  public GH_NumberSlider Slider(string name,double value,int x,int y,double? minimum=null,double? maximum=null,int decimals=4)
  {
   var s=new GH_NumberSlider{NickName=name};double span=Math.Max(5,Math.Abs(value)*2);
   // These are editable UI ranges, not claims about official physical limits.
   s.Slider.Minimum=(decimal)(minimum??Math.Min(-span,value));s.Slider.Maximum=(decimal)(maximum??Math.Max(span,value));s.Slider.DecimalPlaces=decimals;s.SetSliderValue((decimal)value);Add(s,x,y);return s;
  }
  public IGH_Param Control(string name,object value,IReadOnlyList<(string Name,int Value)> choices,int x,int y)
  {
   if(choices.Count>0){var list=new GH_ValueList{NickName=name};list.ListItems.Clear();foreach(var choice in choices)list.ListItems.Add(new GH_ValueListItem(choice.Name,choice.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)){Selected=choice.Value==Convert.ToInt32(value)});if(!list.ListItems.Any(c=>c.Selected))throw new ArgumentException("Unknown named control value.");Add(list,x,y);return list;}
   if(value is bool flag){var toggle=new GH_BooleanToggle{NickName=name,Value=flag};Add(toggle,x,y);return toggle;}
   if(value is Vector3d vector){var p=new Param_Vector{NickName=name};p.SetPersistentData(new GH_Vector(vector));Add(p,x,y);return p;}
   if(value is int integer)return Integer(name,integer,x,y);
   if(value is double number)return Slider(name,number,x,y,decimals:Math.Abs(number-Math.Round(number,4))>1e-9?8:4);
   throw new ArgumentException("Unsupported native control type.");
  }
 }
}

