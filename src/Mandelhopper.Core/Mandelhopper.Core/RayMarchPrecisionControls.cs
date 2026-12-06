// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Pinned OpenCL CalcDistThresh and RayMarching advanced-quality controls.
/// Null on RenderControls preserves all prior native rendering behavior.</summary>
public sealed record RayMarchPrecisionControls(bool ConstantThreshold=false,double Threshold=.01,bool Advanced=false,double DetailMinimum=1e-12,double DetailMaximum=1,double AbsoluteMinimumStep=1e-15,double AbsoluteMaximumStep=3,double RelativeMinimumStep=.01,double RelativeMaximumStep=1e4)
{
 public double MinimumViewDistance {get;init;}
 /// <summary>The file's DE_thresh while neither constant_DE_threshold nor advanced_quality is on: upstream still uses it
 /// (some formulas read it), the Mandelhopper engine does not. 0 = same as Threshold. Official parameter table only;
 /// not written to JSON when 0.</summary>
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
 public double OfficialThreshold {get;init;}
 public void Validate(){if(!double.IsFinite(MinimumViewDistance)||MinimumViewDistance!=0&&(MinimumViewDistance<1e-15||MinimumViewDistance>1e15))throw new ArgumentException("View Minimum Distance requires zero(native default) or1e-15..1e15.");foreach(double v in new[]{Threshold,DetailMinimum,DetailMaximum,AbsoluteMinimumStep,AbsoluteMaximumStep,RelativeMinimumStep,RelativeMaximumStep})if(!double.IsFinite(v)||v<=0||!float.IsFinite((float)v)||(float)v<=0)throw new ArgumentException("March precision needs positive finite FLOAT32 values.");if(DetailMinimum>DetailMaximum||AbsoluteMinimumStep>AbsoluteMaximumStep||RelativeMinimumStep>RelativeMaximumStep)throw new ArgumentException("March precision minimum cannot exceed maximum.");}
}
