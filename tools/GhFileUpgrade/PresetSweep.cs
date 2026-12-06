// SPDX-License-Identifier: GPL-3.0-or-later
// 唯讀實驗：以可用原版 kernel 的 Preset 為基準，把每一個布林設定逐一反轉，看原版合成是否仍可表達、會出現什麼原因。
using System.Collections;
using System.Reflection;
using Mandelhopper.Core;

static class PresetSweep
{
    sealed record Flip(string Path, object Root);

    /// <summary>遞迴找出 record／陣列裡所有 bool 屬性，回傳「反轉後的新 Preset」。</summary>
    public static IEnumerable<(string Path, CapturePreset Preset)> Variants(CapturePreset root)
    {
        foreach (var (path, value) in Walk(root, "Preset", 0)) yield return (path, (CapturePreset)value);
    }

    static object Clone(object o) => o.GetType().GetMethod("<Clone>$")?.Invoke(o, null) ?? (o is Array a ? a.Clone() : o.GetType().GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(o, null)!);

    static IEnumerable<(string, object)> Walk(object node, string path, int depth)
    {
        if (depth > 6) yield break;
        if (node is Array arr)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr.GetValue(i) is not { } item) continue;
                foreach (var (p, changed) in Walk(item, $"{path}[{i}]", depth + 1))
                { var copy = (Array)arr.Clone(); copy.SetValue(changed, i); yield return (p, copy); }
            }
            yield break;
        }
        var t = node.GetType();
        if (t.Namespace != "Mandelhopper.Core") yield break;
        foreach (var prop in t.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(p => p.CanRead && p.SetMethod is not null && p.GetIndexParameters().Length == 0))
        {
            object? value;
            try { value = prop.GetValue(node); } catch { continue; }
            if (prop.PropertyType == typeof(bool))
            {
                var copy = Clone(node); prop.SetValue(copy, !(bool)value!);
                yield return ($"{path}.{prop.Name}={!(bool)value!}", copy);
            }
            else if (value is not null && !prop.PropertyType.IsPrimitive && prop.PropertyType != typeof(string) && (prop.PropertyType.IsArray || prop.PropertyType.Namespace == "Mandelhopper.Core") && !prop.PropertyType.IsEnum && !prop.PropertyType.IsValueType)
            {
                foreach (var (p, changed) in Walk(value, $"{path}.{prop.Name}", depth + 1))
                { var copy = Clone(node); prop.SetValue(copy, changed); yield return (p, copy); }
            }
        }
    }
}
