// SPDX-License-Identifier: GPL-3.0-or-later
// Complete Mandelbulber 2.34 parameter table (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase A).
// The scene's single source of truth for the official kernel path: every parameter upstream registers
// (InitParams / InitFractalParams), with upstream's own text form (cSettings formatFullText). Built by the
// upstream decoder (native host, Backends) — never by re-interpreting values here. Immutable.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;

namespace Mandelhopper.Core;

public sealed class OfficialParameterTable : IEquatable<OfficialParameterTable>
{
    readonly ImmutableList<(string Section, string Key)> order;
    readonly ImmutableDictionary<(string Section, string Key), string> values;
    readonly ImmutableList<string> header;

    OfficialParameterTable(ImmutableList<string> header, ImmutableList<(string, string)> order, ImmutableDictionary<(string, string), string> values)
    {
        this.header = header; this.order = order; this.values = values;
    }

    public int Count => order.Count;
    public IEnumerable<(string Section, string Key, string Value)> Entries => order.Select(k => (k.Section, k.Key, values[k]));
    public IEnumerable<string> Sections => order.Select(k => k.Section).Distinct();

    /// <summary>Parses upstream full settings text ("[section]" lines, "key value;" lines).</summary>
    public static OfficialParameterTable Parse(string fullText)
    {
        ArgumentNullException.ThrowIfNull(fullText);
        var head = ImmutableList.CreateBuilder<string>();
        var keys = ImmutableList.CreateBuilder<(string, string)>();
        var map = ImmutableDictionary.CreateBuilder<(string, string), string>();
        string section = "";
        string? pending = null; // a value spanning lines until the line ending with ';'
        bool description = false; // upstream's [description] section is free text (no keys) up to the next section
        foreach (var raw in fullText.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            bool sectionLine = line.StartsWith('[') && line.EndsWith(']');
            if (description && !sectionLine) { head.Add(line); continue; }
            if (pending is null)
            {
                if (line.Length == 0) continue;
                if (line.StartsWith('#')) { if (keys.Count == 0) head.Add(line); continue; }
                if (sectionLine)
                {
                    description = line == "[description]";
                    if (description) head.Add(line); else section = line[1..^1];
                    continue;
                }
                if (section.Length == 0) throw new FormatException("⟦Parameter appears before any [section]‖參數出現在任何 [section] 之前⟧: " + line);
                pending = line;
            }
            else pending += "\n" + line;
            if (!pending.EndsWith(';')) continue;
            string entry = pending[..^1]; pending = null;
            int space = entry.IndexOf(' ');
            string key = space < 0 ? entry : entry[..space];
            string value = space < 0 ? "" : entry[(space + 1)..];
            if (!map.TryAdd((section, key), value)) throw new FormatException($"⟦Duplicate parameter‖重複的參數⟧ {section}/{key}");
            keys.Add((section, key));
        }
        if (pending is not null) throw new FormatException("⟦The last parameter is missing its terminating semicolon‖最後一個參數缺少結尾分號⟧");
        if (keys.Count == 0) throw new FormatException("⟦No parameters‖沒有任何參數⟧");
        return new(head.ToImmutable(), keys.ToImmutable(), map.ToImmutable());
    }

    /// <summary>Upstream full settings text; Parse(ToText()) equals this table.</summary>
    public string ToText()
    {
        var sb = new StringBuilder();
        foreach (var h in header) sb.Append(h).Append('\n');
        string section = "";
        foreach (var k in order)
        {
            if (k.Section != section) { section = k.Section; sb.Append('[').Append(section).Append("]\n"); }
            // "key value;" exactly as upstream writes it; an empty value keeps its space ("key ;"),
            // otherwise upstream treats the key as absent and restores the default.
            sb.Append(k.Key).Append(' ').Append(values[k]).Append(";\n");
        }
        return sb.ToString();
    }

    public bool Contains(string section, string key) => values.ContainsKey((section, key));
    public string? Get(string section, string key) => values.TryGetValue((section, key), out var v) ? v : null;

    /// <summary>Returns a table with one value replaced (upstream text form). The key must already exist:
    /// parameters are registered by upstream, never invented here.</summary>
    public OfficialParameterTable Set(string section, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.IndexOfAny(new[] { ';', '\n', '\r' }) >= 0) throw new ArgumentException("⟦Parameter values cannot contain semicolons or line breaks‖參數值不可包含分號或換行⟧: " + section + "/" + key);
        if (!values.ContainsKey((section, key))) throw new ArgumentException($"⟦Parameter is not registered by the official engine‖原版沒有註冊這個參數⟧: {section}/{key}");
        return values[(section, key)] == value ? this : new(header, order, values.SetItem((section, key), value));
    }

    /// <summary>Upstream registers a primitive's, material's or light's parameters only when the object exists
    /// (InitPrimitiveParams / InitMaterialParams / InitLightParams, called while decoding a file that names it); a new
    /// scene has only material 1 and no light. Keys of that form may be added.</summary>
    public static bool IsDynamic(string section, string key) => section == "main_parameters" && DynamicKey.IsMatch(key);
    static readonly System.Text.RegularExpressions.Regex DynamicKey = new("^(primitive_[a-z]+_[1-9][0-9]*|mat[1-9][0-9]*|light[1-9][0-9]*)_[A-Za-z0-9_]+$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Sets a registered key, or adds a dynamic (primitive) key at the end of its section; upstream gives the
    /// primitive's other parameters their defaults when it reads the text.</summary>
    public OfficialParameterTable SetOrAdd(string section, string key, string value)
    {
        if (values.ContainsKey((section, key))) return Set(section, key, value);
        if (!IsDynamic(section, key)) throw new ArgumentException($"⟦Parameter is not registered by the official engine‖原版沒有註冊這個參數⟧: {section}/{key}");
        if (value.IndexOfAny(new[] { ';', '\n', '\r' }) >= 0) throw new ArgumentException("⟦Parameter values cannot contain semicolons or line breaks‖參數值不可包含分號或換行⟧: " + section + "/" + key);
        int at = order.FindLastIndex(k => k.Section == section);
        if (at < 0) throw new ArgumentException("⟦Section not found‖找不到 [⟧" + section + "]");
        return new(header, order.Insert(at + 1, (section, key)), values.Add((section, key), value));
    }

    /// <summary>Keys whose text differs, plus keys present in only one table.</summary>
    public IEnumerable<(string Section, string Key, string? Mine, string? Other)> Differences(OfficialParameterTable other)
    {
        foreach (var k in order)
        {
            string? o = other.Get(k.Section, k.Key);
            if (o != values[k]) yield return (k.Section, k.Key, values[k], o);
        }
        foreach (var k in other.order) if (!values.ContainsKey(k)) yield return (k.Section, k.Key, null, other.values[k]);
    }

    public bool Equals(OfficialParameterTable? other) => other is not null && Count == other.Count && !Differences(other).Any();
    public override bool Equals(object? obj) => Equals(obj as OfficialParameterTable);
    public override int GetHashCode() => HashCode.Combine(Count, values.GetValueOrDefault(order[0]));
}
