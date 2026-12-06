// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace Mandelhopper.Core;

public sealed record PresetLibraryAsset(string File, long Bytes, string Sha256);
public sealed record PresetLibraryManifest(string Format, int Version, string Engine, string Name,
    string Notes, string PresetSha256, PresetLibraryAsset[] Assets);
public sealed record PresetLibraryEntry(string Folder, string Name, string Notes, int Assets);
public sealed record LoadedCapturePreset(CapturePreset Preset, PresetLibraryEntry Entry);

/// <summary>Portable, checksummed render settings. Does not contain a Field, camera or renderer.</summary>
public static class CapturePresetLibrary
{
    public const int MaximumJsonBytes = 4 * 1024 * 1024;
    public const long MaximumAssetBytes = 256L * 1024 * 1024;
    public const long MaximumTotalBytes = 512L * 1024 * 1024;
    public const int MaximumAssets = 64;
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IgnoreReadOnlyProperties = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow, MaxDepth = 64 };
    static readonly HashSet<string> PathKeys = new(StringComparer.Ordinal) {
        "Path", "ColorPath", "LuminosityPath", "DiffusionPath", "RoughnessPath", "NormalMapPath",
        "ReflectancePath", "DisplacementPath", "TexturePath", "EnvironmentPath", "LightMapPath" };

    public static void Validate(CapturePreset p)
    {
        ArgumentNullException.ThrowIfNull(p);
        p.March?.Validate(); p.Background?.Validate(); p.Fog?.Validate(); p.Material?.Validate();
        p.Lighting?.Validate(); p.AmbientOcclusion?.Validate(); p.Environment?.Validate();
        p.AuxiliaryLights?.Validate(); p.Effects?.Validate(); p.CameraEffects?.Validate();
        p.Texture?.Validate(); p.Coloring?.Validate();
    }

    static JsonNode Tree(CapturePreset p) => JsonSerializer.SerializeToNode(p, Json)!;
    public static CapturePreset Snapshot(CapturePreset p) { Validate(p); return Tree(p).Deserialize<CapturePreset>(Json)!; }
    static void Paths(JsonNode? node, Func<string,string> map)
    {
        if (node is JsonObject o) foreach (var pair in o.ToArray()) {
            if (PathKeys.Contains(pair.Key) && pair.Value is JsonValue v && v.TryGetValue<string>(out var path)) {
                if (!string.IsNullOrWhiteSpace(path)) o[pair.Key] = map(path);
            } else Paths(pair.Value, map);
        }
        else if (node is JsonArray a) foreach (var item in a) Paths(item, map);
    }
    static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
    static void PlainName(string name) {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || name != Path.GetFileName(name) ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.') || name.EndsWith(' ') || name is "." or "..")
            throw new ArgumentException("Use a plain preset name (1..100 characters, no path).");
    }
    static string Folder(string path) {
        if (!Path.IsPathFullyQualified(path) || !Directory.Exists(path)) throw new ArgumentException("Existing absolute folder required.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
    static void NoLinks(string path) {
        for (string? current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("Preset bundles cannot use symbolic links or junctions: " + current);
    }
    static byte[] SmallFile(string file) {
        NoLinks(file);
        using var s = File.OpenRead(file);
        if (s.Length > MaximumJsonBytes) throw new IOException("Preset JSON exceeds 4 MiB.");
        var b = new byte[checked((int)s.Length)]; s.ReadExactly(b); return b;
    }
    static string AssetPath(string folder, string relative) {
        if (string.IsNullOrEmpty(relative) || relative.Length > 90) throw new IOException("Invalid bundled asset name.");
        if (!relative.StartsWith("assets/", StringComparison.Ordinal) || relative[7..] != Path.GetFileName(relative[7..]) ||
            relative.Contains('\\') || relative.Contains(':') || relative.Contains("..")) throw new IOException("Invalid bundled asset path.");
        string full = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
        NoLinks(full); return full;
    }
    static string Transfer(string source, string? target, CancellationToken token, out long bytes) {
        using var input = File.OpenRead(source);
        if (input.Length > MaximumAssetBytes) throw new IOException("One preset asset exceeds 256 MiB.");
        using var output = target is null ? null : new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[65536]; bytes = 0;
        for (int count; (count = input.Read(buffer)) > 0;) {
            token.ThrowIfCancellationRequested(); bytes += count;
            if (bytes > MaximumAssetBytes) throw new IOException("One preset asset exceeds 256 MiB.");
            hash.AppendData(buffer, 0, count); output?.Write(buffer, 0, count);
        }
        token.ThrowIfCancellationRequested(); return Convert.ToHexString(hash.GetHashAndReset());
    }

    public static string Save(CapturePreset preset, string parent, string name, string notes = "", CancellationToken token = default)
    {
        var frozen = Snapshot(preset); parent = Folder(OutputFolder.Prepare(parent)); PlainName(name);
        if (notes.Length > 16384) throw new ArgumentException("Preset notes exceed 16384 characters.");
        token.ThrowIfCancellationRequested(); string folder = ""; FileStream? lease = null;
        for (int i = 0; i < 10000; i++) {
            string candidate = Path.Combine(parent, name + (i == 0 ? "" : "-" + i.ToString("D3")) + ".render-preset");
            if (Directory.Exists(candidate) || File.Exists(candidate)) continue;
            try { lease = new FileStream(candidate + ".lock", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (IOException) when (File.Exists(candidate + ".lock")) { continue; }
            if (Directory.Exists(candidate) || File.Exists(candidate)) { lease.Dispose(); lease = null; continue; }
            folder = candidate; break;
        }
        if (lease is null) throw new IOException("Cannot reserve preset name.");
        using (lease) {
            bool complete = false;
            try {
                Directory.CreateDirectory(folder); Directory.CreateDirectory(Path.Combine(folder, "assets"));
                var tree = Tree(frozen); var assets = new Dictionary<string,PresetLibraryAsset>(StringComparer.Ordinal);
                var sources = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase); long total = 0;
                Paths(tree, source => {
                    token.ThrowIfCancellationRequested();
                    if (!Path.IsPathFullyQualified(source)) throw new ArgumentException("Every nonempty image path, including disabled layers, must be absolute and readable.");
                    source = Path.GetFullPath(source); if (sources.TryGetValue(source, out var cached)) return cached;
                    if (assets.Count >= MaximumAssets) throw new IOException("Preset exceeds 64 distinct image assets.");
                    string temp = Path.Combine(folder, "assets", Guid.NewGuid().ToString("N") + ".partial");
                    string hash = Transfer(source, temp, token, out long bytes);
                    string ext = Path.GetExtension(source).ToLowerInvariant();
                    if (ext.Length is <2 or >12 || !ext[1..].All(char.IsAsciiLetterOrDigit)) ext = ".bin";
                    string relative = "assets/" + hash.ToLowerInvariant() + ext;
                    if (!assets.ContainsKey(relative)) {
                        total += bytes; if (total > MaximumTotalBytes) throw new IOException("Preset assets exceed 512 MiB.");
                        File.Move(temp, Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar)));
                        assets.Add(relative, new(relative, bytes, hash));
                    } else File.Delete(temp);
                    sources.Add(source, relative); return relative;
                });
                byte[] payload = JsonSerializer.SerializeToUtf8Bytes(tree, Json);
                if (payload.Length > MaximumJsonBytes) throw new IOException("Preset JSON exceeds 4 MiB.");
                File.WriteAllBytes(Path.Combine(folder, "preset.json"), payload);
                var manifest = new PresetLibraryManifest("mandelhopper-render-preset", 1, typeof(CapturePresetLibrary).Assembly.GetName().Version!.ToString(), name, notes, Hash(payload), assets.Values.ToArray());
                token.ThrowIfCancellationRequested();
                // Manifest is the commit marker; incomplete folders are never offered by Browse.
                File.WriteAllBytes(Path.Combine(folder, "manifest.json"), JsonSerializer.SerializeToUtf8Bytes(manifest, Json));
                complete = true; return folder;
            } finally {
                if (!complete) try { Directory.Delete(folder, true); } catch { /* Preserve the original error. */ }
            }
        }
    }

    static PresetLibraryManifest Manifest(string folder) {
        var m = JsonSerializer.Deserialize<PresetLibraryManifest>(SmallFile(Path.Combine(folder, "manifest.json")), Json) ?? throw new IOException("Empty preset manifest.");
        if (m.Format != "mandelhopper-render-preset" || m.Version != 1 || m.Assets is null || m.Assets.Length > MaximumAssets ||
            string.IsNullOrEmpty(m.Name) || m.Notes is null || m.Notes.Length > 16384 || m.PresetSha256 is null || m.PresetSha256.Length != 64)
            throw new IOException("Unsupported or invalid render preset manifest.");
        return m;
    }
    public static LoadedCapturePreset Load(string folder, CancellationToken token = default) {
        folder = Folder(folder); NoLinks(folder); token.ThrowIfCancellationRequested(); var m = Manifest(folder);
        byte[] payload = SmallFile(Path.Combine(folder, "preset.json"));
        if (!string.Equals(Hash(payload), m.PresetSha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("Preset settings checksum mismatch.");
        var verified = new Dictionary<string,string>(StringComparer.Ordinal); long total = 0;
        foreach (var a in m.Assets) {
            token.ThrowIfCancellationRequested(); string file = AssetPath(folder, a.File);
            if (a.Bytes < 0 || a.Bytes > MaximumAssetBytes || a.Bytes > MaximumTotalBytes - total || a.Sha256 is null || a.Sha256.Length != 64)
                throw new IOException("Invalid preset asset size/hash.");
            total += a.Bytes;
            if (new FileInfo(file).Length != a.Bytes || !string.Equals(Transfer(file, null, token, out long bytes), a.Sha256, StringComparison.OrdinalIgnoreCase) || bytes != a.Bytes)
                throw new IOException("Preset asset checksum mismatch: " + a.File);
            if (!verified.TryAdd(a.File, file)) throw new IOException("Duplicate preset asset.");
        }
        var tree = JsonNode.Parse(payload, documentOptions: new() { MaxDepth = 64 }) ?? throw new IOException("Empty preset settings.");
        Paths(tree, relative => verified.TryGetValue(relative, out var full) ? full : throw new IOException("Unlisted image reference in preset: " + relative));
        token.ThrowIfCancellationRequested(); var preset = tree.Deserialize<CapturePreset>(Json) ?? throw new IOException("Empty render preset.");
        Validate(preset); return new(preset, new(folder, m.Name, m.Notes, m.Assets.Length));
    }
    public static PresetLibraryEntry[] Browse(string parent, CancellationToken token = default) {
        parent = Folder(parent); var result = new List<PresetLibraryEntry>();
        foreach (var folder in Directory.EnumerateDirectories(parent, "*.render-preset").OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) {
            token.ThrowIfCancellationRequested(); if (result.Count >= 512) throw new IOException("Library exceeds 512 presets; split it into folders.");
            NoLinks(folder); if (!File.Exists(Path.Combine(folder, "manifest.json"))) continue;
            var m = Manifest(folder); result.Add(new(folder, m.Name, m.Notes, m.Assets.Length));
        }
        return result.ToArray();
    }
}
