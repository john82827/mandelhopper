// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.OfficialCore;
namespace Mandelhopper.Core;
// Retained public metadata contract; generated official registry replaces the old
// manually maintained per-formula parameter/Step builders.
public sealed record FractFormulaBinding(int FormulaId,string SourceKey,bool Transform,string[] ParameterKeys,string[] StepTypes);
public static class FractOrbitBindings {
 public static bool Supports(int id)=>id==10000||OfficialGpuSources.SupportsGpu(id);
 public static bool IsTransform(int id)=>Supports(id)&&FractOfficialSource.Metadata(id).DeFunction==99;
 public static IReadOnlyList<FractFormulaBinding> All=>FractSchema.FormulaChoices().Select(c=>int.Parse(c.Value,System.Globalization.CultureInfo.InvariantCulture)).Where(Supports).Select(id=>new FractFormulaBinding(id,FractSchema.Formula(id)!.SourceKey,IsTransform(id),FractSchema.GroupKeys("fractal"),new[]{"OfficialKernelStep"})).ToArray();
}
