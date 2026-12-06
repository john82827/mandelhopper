// SPDX-License-Identifier: GPL-3.0-or-later
// The official scene an import carries (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase B): the loaded document
// exactly as read, whose complete OfficialParameterTable is produced by the upstream decoder (native host,
// Backends) the first time the official kernel path asks for it. Holding the document instead of decoding
// eagerly keeps the import itself free of the native host: the existing engine's import never loads it.
// Equality is by document text, so two imports of the same file stay equal (CapturePreset record equality).
using System;
using System.Threading;

namespace Mandelhopper.Core;

public sealed class OfficialSceneSource : IEquatable<OfficialSceneSource>
{
    readonly int hash;
    OfficialParameterTable table;

    public OfficialSceneSource(FractDocument document)
    {
        Document = document ?? throw new ArgumentNullException(nameof(document));
        if (document.Format == "application") throw new ArgumentException("⟦Application settings are not a complete scene and cannot be used as an official scene source.‖Application settings 不是完整場景，不能當作原版場景來源。⟧");
        hash = StringComparer.Ordinal.GetHashCode(document.Text);
    }

    /// <summary>The document as loaded (not the compatibility-normalized copy): upstream converts legacy keys itself.</summary>
    public FractDocument Document { get; }

    /// <summary>The complete parameter table, decoded once by <paramref name="decode"/> (the upstream decoder) and kept.</summary>
    public OfficialParameterTable Table(Func<FractDocument, OfficialParameterTable> decode)
    {
        ArgumentNullException.ThrowIfNull(decode);
        var known = Volatile.Read(ref table);
        if (known is not null) return known;
        var decoded = decode(Document) ?? throw new InvalidOperationException("⟦Official decoding produced no parameter table.‖原版解碼沒有產生參數表。⟧");
        return Interlocked.CompareExchange(ref table, decoded, null) ?? decoded;
    }

    public bool Equals(OfficialSceneSource other) => other is not null && (ReferenceEquals(this, other) || string.Equals(Document.Text, other.Document.Text, StringComparison.Ordinal));
    public override bool Equals(object obj) => Equals(obj as OfficialSceneSource);
    public override int GetHashCode() => hash;
}
