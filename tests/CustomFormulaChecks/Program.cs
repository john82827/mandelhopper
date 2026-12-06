// SPDX-License-Identifier: GPL-3.0-or-later
// Survey: which Orbit recipes' OpenCL bodies (OpenClEmitter.Body) only use state that upstream's custom formula
// interface (CustomIteration(z, fractal, aux)) can hold across iterations.
using System.Reflection;
using System.Text.RegularExpressions;
using Mandelhopper.Orbit;

var recipes = typeof(OrbitRecipe).Assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
    .Where(m => m.ReturnType == typeof(OrbitRecipe) && m.GetParameters().Length == 0).ToArray();
var builtins = new HashSet<string>("float float2 float3 float4 int uint bool if else for return while break continue const fabs sqrt pow pown sin cos tan asin acos atan atan2 exp log log2 exp2 fmin fmax min max clamp sign dot length normalize cross floor ceil round fmod copysign native_sqrt native_sin native_cos native_recip native_divide mix select isnan isinf hypot cbrt trunc rsqrt half_sqrt step smoothstep x y z w xy xz yz xyz yzx zxy zx yx zy xw yw zw f true false sinh cosh tanh atanh asinh acosh ldexp frexp fdim fract rint erf powr rootn remainder sincos convert_int convert_float as_int as_float abs pragma OPENCL FP_CONTRACT OFF ON e".Split(' '));
var mapped = new HashSet<string>("z de color const_c i orbit_r actual_scale actual_scale_a".Split(' '));
var free = new Dictionary<string, int>(); int ok = 0, failed = 0, total = 0; var blockers = new Dictionary<string, List<string>>();
foreach (var m in recipes)
{
    OrbitRecipe r; try { r = (OrbitRecipe)m.Invoke(null, null)!; } catch { continue; }
    total++;
    string body; try { body = OpenClEmitter.Body(r.Program); } catch (Exception e) { failed++; continue; }
    var declared = new HashSet<string>(Regex.Matches(body, @"\b(?:float[234]?|int|uint|bool|float4\*|float2\*)\s+([A-Za-z_]\w*)").Select(x => x.Groups[1].Value));
    foreach (Match d in Regex.Matches(body, @"(?:float[234]?|int|bool)\s+[A-Za-z_]\w*\s*=[^;,]*((?:,\s*[A-Za-z_]\w*\s*(?:=[^;,]*)?)+);")) foreach (Match n in Regex.Matches(d.Groups[1].Value, @",\s*([A-Za-z_]\w*)")) declared.Add(n.Groups[1].Value);
    var tokens = Regex.Matches(Regex.Replace(body, @"\d+\.?\d*(?:E[+-]?\d+)?f?", " "), @"(?<![\.\w])([A-Za-z_]\w*)").Select(x => x.Groups[1].Value).Where(t => !builtins.Contains(t) && !declared.Contains(t) && !mapped.Contains(t)).Distinct().ToArray();
    // struct members like state->x appear as "state" then "x" (member after ->): count the base names only
    if (tokens.Length == 0) ok++;
    foreach (var t in tokens) { free[t] = free.GetValueOrDefault(t) + 1; (blockers.TryGetValue(t, out var l) ? l : blockers[t] = new()).Add(r.Name); }
}
Console.WriteLine($"recipe {total} 個；Body 產生失敗 {failed}；只用可對應狀態的 {ok}");
foreach (var kv in free.OrderByDescending(k => k.Value).Take(40)) Console.WriteLine($"  {kv.Key}：{kv.Value}（例 {string.Join("、", blockers[kv.Key].Take(3))}）");
