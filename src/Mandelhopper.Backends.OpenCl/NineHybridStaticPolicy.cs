// SPDX-License-Identifier: GPL-3.0-or-later
using System.Linq;using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
internal static class NineHybridStaticPolicy
{
 // Generated source and the packed interpreter must agree at GPU precision.
 // Expand this operation whitelist only after rendered-depth and orbit parity checks.
 public static bool Supports(OrbitProgram program){
  if(!NineHybridCode.IsNine(program))return false;
  var descriptors=program.Steps.Skip(1).Take(9).Cast<NineHybridDescriptorStep>().ToArray();
  int slot=-1;
  foreach(var step in program.Steps.Skip(10)){
   if(step is NineHybridBeginStep begin){slot=begin.Slot;continue;}
   if(step is NineHybridEndStep){slot=-1;continue;}
   if(slot<0||!descriptors[slot].Enabled||descriptors[slot].Weight==0)continue;
   if(step is not (TranslateStep or EulerRotationStep or BoxFoldStep or SphericalFoldStep or ScaleStep))return false;
   if(step is ScaleStep scale&&scale.Derivative!=DerivativePolicy.MultiplyAbsolutePlusOne)return false;
  }
  return true;
 }
}
