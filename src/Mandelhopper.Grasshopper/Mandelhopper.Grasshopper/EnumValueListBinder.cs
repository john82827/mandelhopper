using System.Collections.Generic;
using Grasshopper.Kernel;
using Mandelhopper.Orbit.Grasshopper;
namespace Mandelhopper.Grasshopper;
internal static class EnumValueListBinder
{
 public static void Populate(IGH_Param input,IReadOnlyList<(string Name,int Value)> values)=>ValueListChoices.Populate(input,values);
}
