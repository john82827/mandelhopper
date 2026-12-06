// SPDX-License-Identifier: GPL-3.0-or-later
// Parameter patches (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phases C/D): what a GH component writes into the
// complete upstream parameter table, computed in SolveInstance from the same inputs as its native output.
// Every key a component writes must be inside its declared ownership (OfficialParameterOwnership): two
// components never write the same key. A component that cannot express its inputs in upstream parameters
// records why ("unexpressible"); such a scene does not go to the official kernel.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record OfficialPatchEntry(string Owner, string Section, string Key, string Value);

public sealed class OfficialParameterPatch
{
    public static readonly OfficialParameterPatch Empty = new(ImmutableArray<OfficialPatchEntry>.Empty, ImmutableArray<string>.Empty);

    OfficialParameterPatch(ImmutableArray<OfficialPatchEntry> entries, ImmutableArray<string> unexpressible, OfficialSceneSource? document = null)
    {
        Entries = entries; Unexpressible = unexpressible; Document = document;
    }

    /// <summary>The patch of a Field straight from Fract Scene: the loaded document's complete table is the base
    /// (plan 3.3: defaults &lt;- loaded document &lt;- patches); components after it add their entries on top.</summary>
    public static OfficialParameterPatch FromDocument(OfficialSceneSource document) => new(ImmutableArray<OfficialPatchEntry>.Empty, ImmutableArray<string>.Empty, document ?? throw new ArgumentNullException(nameof(document)));

    /// <summary>The loaded document this patch starts from, or null when it starts from upstream's defaults.</summary>
    public OfficialSceneSource? Document { get; }

    public ImmutableArray<OfficialPatchEntry> Entries { get; }
    /// <summary>Reasons ("owner: why") the authored scene has no upstream parameter form.</summary>
    public ImmutableArray<string> Unexpressible { get; }
    public bool Expressible => Unexpressible.IsEmpty;

    /// <summary>Writes one upstream value. Throws when the key is outside the owner's declared range.</summary>
    public OfficialParameterPatch Set(string owner, string section, string key, object value)
    {
        OfficialParameterOwnership.Require(owner, section, key);
        return new(Entries.Add(new(owner, section, key, Format(value, section, key))), Unexpressible, Document);
    }

    /// <summary>Upstream text of a value for one registered key: colours as 16-bit hex, CVector4 with W.</summary>
    public static string Format(object value, string section, string key)
    {
        var spec = FractSchema.Spec(section, key);
        // enumerations: upstream's text is the option name (cSettings writes "point", "directional", ...)
        if (spec is { Options.Length: > 0 } && value is int or Enum)
        {
            int index = Convert.ToInt32(value, CultureInfo.InvariantCulture);
            if (index >= 0 && index < spec.Options.Length) return spec.Options[index];
        }
        if (value is Vector4d v && spec is not null)
        {
            if (spec.Kind == "color") return FractDocument.FormatColor(v);
            if (spec.Cpp.StartsWith("CVector4", StringComparison.Ordinal)) return FractDocument.FormatVector(v) + " " + FractDocument.FormatNumber(v.W);
        }
        return Format(value);
    }

    public OfficialParameterPatch Main(string owner, string key, object value) => Set(owner, "main_parameters", key, value);

    public OfficialParameterPatch Block(string owner, string reason) => new(Entries, Unexpressible.Add(owner + ": " + reason), Document);

    /// <summary>This patch followed by <paramref name="later"/> (an outer component wrapping this one).</summary>
    public OfficialParameterPatch Then(OfficialParameterPatch later)
    {
        ArgumentNullException.ThrowIfNull(later);
        if (later.Document is not null && Document is not null && !Equals(later.Document, Document))
            return new(Entries.AddRange(later.Entries), Unexpressible.AddRange(later.Unexpressible).Add("⟦Field: two different loaded documents cannot form one official scene‖兩個不同的載入文件不能組成同一個原版場景⟧"), Document);
        return new(Entries.AddRange(later.Entries), Unexpressible.AddRange(later.Unexpressible), Document ?? later.Document);
    }

    /// <summary>Only the entries / reasons of owners accepted by <paramref name="keep"/>.</summary>
    public OfficialParameterPatch Only(Func<string, bool> keep)
    {
        ArgumentNullException.ThrowIfNull(keep);
        return new(Entries.Where(e => keep(e.Owner)).ToImmutableArray(), Unexpressible.Where(r => keep(r.Split(':')[0])).ToImmutableArray(), Document);
    }

    /// <summary>Keys written by more than one owner (an ownership error, never expected).</summary>
    public IEnumerable<(string Section, string Key, string[] Owners)> Conflicts()
        => Entries.GroupBy(e => (e.Section, e.Key)).Select(g => (g.Key.Section, g.Key.Key, g.Select(e => e.Owner).Distinct().ToArray())).Where(c => c.Item3.Length > 1);

    /// <summary>Applies the patch to a complete table in order (later entries of the same owner win).</summary>
    public OfficialParameterTable ApplyTo(OfficialParameterTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!Expressible) throw new InvalidOperationException("⟦Scene cannot be expressed with official parameters‖場景無法以原版參數表示⟧: " + string.Join("; ", Unexpressible));
        var conflict = Conflicts().FirstOrDefault();
        if (conflict.Owners is not null) throw new InvalidOperationException(Mandelhopper.Core.Bilingual.T($"{conflict.Section}/{conflict.Key} is written by several components: {string.Join(", ", conflict.Owners)}", $"{conflict.Section}/{conflict.Key} 同時由 {string.Join("、", conflict.Owners)} 寫入"));
        foreach (var e in Entries) table = table.SetOrAdd(e.Section, e.Key, e.Value);
        return table;
    }

    /// <summary>Upstream text form (cSettings): booleans true/false, invariant numbers, XYZ vectors.</summary>
    public static string Format(object value) => value switch
    {
        null => throw new ArgumentNullException(nameof(value)),
        string s => s,
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        double d => FractDocument.FormatNumber(d),
        float f => FractDocument.FormatNumber(f),
        Vector4d v => FractDocument.FormatVector(v),
        Enum e => Convert.ToInt32(e, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        _ => throw new ArgumentException("⟦Cannot convert to an official parameter value‖無法轉成原版參數值⟧: " + value.GetType().Name)
    };
}

/// <summary>A Field's patch, valid only for the root it was computed for: a component that rebuilds the Field
/// without knowing about patches leaves a stale patch behind, which <see cref="FieldGraph.OfficialPatch"/> ignores.</summary>
public sealed record FieldOfficialPatch(FieldNode Root, OfficialParameterPatch Patch);

/// <summary>Computing a patch never breaks a component's native output: a failure becomes an unexpressible reason.</summary>
public static class OfficialPatchGuard
{
    public static OfficialParameterPatch Compute(string owner, Func<OfficialParameterPatch> compute)
    {
        try { return compute(); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or FormatException or InvalidCastException)
        { return OfficialParameterPatch.Empty.Block(owner, "⟦Patch calculation failed‖補丁計算失敗⟧: " + e.Message); }
    }

    /// <summary>Same, for a component whose inputs may carry no patch (then null: the output has none either).</summary>
    public static OfficialParameterPatch? ComputeOptional(string owner, Func<OfficialParameterPatch?> compute)
    {
        try { return compute(); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or FormatException or InvalidCastException)
        { return OfficialParameterPatch.Empty.Block(owner, "⟦Patch calculation failed‖補丁計算失敗⟧: " + e.Message); }
    }
}

/// <summary>The exact Capture Preset instances Fract Scene produced for a loaded document. A preset changed by any
/// component is a new instance (records are immutable), so it is no longer found here and its own patch is used instead.</summary>
public static class OfficialImportedPresets
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CapturePreset, OfficialSceneSource> imported = new();

    public static CapturePreset Register(CapturePreset preset, OfficialSceneSource source) { imported.AddOrUpdate(preset, source); return preset; }

    /// <summary>True when <paramref name="preset"/> is unchanged from the import of <paramref name="source"/>.</summary>
    public static bool IsUnchangedImportOf(CapturePreset? preset, OfficialSceneSource source)
        => preset is not null && imported.TryGetValue(preset, out var from) && Equals(from, source);
}
