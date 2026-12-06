// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace Mandelhopper.Core;

public sealed record FractCatalogEntry(int Index,string Name,string Path,bool Ready,string SourceSha256,string[] PrimaryRoots,int DeferredCount){public string[] MissingImageWarnings{get;init;}=Array.Empty<string>();}
public sealed record FractCatalogSnapshot(string CoreSha256,FractCatalogEntry[] Entries)
{
 public string SharedDirectory { get; init; } = "";
 [JsonIgnore] public bool RevalidatedForCurrentCore { get; init; }
 public FractCatalogEntry[] Select(int filter)=>filter switch
 {
  0=>Entries,
  1=>Entries.Where(x=>x.Ready).ToArray(),
  2=>Entries.Where(x=>!x.Ready).ToArray(),
  _=>throw new ArgumentOutOfRangeException(nameof(filter),"Filter must be All=0, Ready=1 or Blocked=2.")
 };
}
public static class FractCoverageCatalog
{
 public static FractCatalogSnapshot Read(string path,CancellationToken cancellation=default)
 {
  cancellation.ThrowIfCancellationRequested();
  if(!Path.IsPathFullyQualified(path))throw new ArgumentException("Absolute catalog.json path required.");
  var info=new FileInfo(path);if(!info.Exists||info.Length is <1 or >8388608)throw new InvalidDataException("Missing or oversized Fract catalog (8 MiB limit).");
  var catalog=JsonSerializer.Deserialize<FractCatalogSnapshot>(File.ReadAllBytes(path),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Empty Fract catalog.");
  // 1.0.0: relative entry paths and shared directory are resolved against the catalog.json folder (portable catalogs shipped with the package).
  string catalogFolder=Path.GetDirectoryName(Path.GetFullPath(path))!;
  string Absolute(string? p)=>string.IsNullOrEmpty(p)||Path.IsPathFullyQualified(p)?p??"":Path.GetFullPath(Path.Combine(catalogFolder,p));
  catalog=catalog with{SharedDirectory=Absolute(catalog.SharedDirectory),Entries=catalog.Entries?.Select(e=>e is null?e!:e with{Path=Absolute(e.Path)}).ToArray()!};
  string current=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(FractScenes).Assembly.Location)));
  bool revalidate=!string.Equals(catalog.CoreSha256,current,StringComparison.OrdinalIgnoreCase);
  if(catalog.SharedDirectory is null||catalog.SharedDirectory.Length>0&&!Path.IsPathFullyQualified(catalog.SharedDirectory))throw new InvalidDataException("Invalid catalog shared-directory context.");
  if(catalog.Entries is null||catalog.Entries.Length>100000)throw new InvalidDataException("Invalid Fract catalog entry count.");
  var ids=new HashSet<int>();var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var entries=new List<FractCatalogEntry>(catalog.Entries.Length);
  foreach(var entry in catalog.Entries)
  {
   cancellation.ThrowIfCancellationRequested();
   if(entry.Index<0||string.IsNullOrWhiteSpace(entry.Name)||!Path.IsPathFullyQualified(entry.Path)||!ids.Add(entry.Index)||!paths.Add(entry.Path)||entry.PrimaryRoots is null)throw new InvalidDataException("Invalid or duplicate Fract catalog entry.");
   var file=new FileInfo(entry.Path);if(!file.Exists||file.Length is <1 or >FractDocument.MaximumBytes)throw new InvalidDataException("Missing or oversized source: "+entry.Path);
   byte[] bytes=File.ReadAllBytes(entry.Path);string hash=Convert.ToHexString(SHA256.HashData(bytes));
   if(!string.Equals(hash,entry.SourceSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Source changed since audit: "+entry.Path);
   if(!revalidate&&(entry.MissingImageWarnings?.Length??0)==0){entries.Add(entry);continue;}
   try
   {
    // A binary version or an unrelated preview change is not proof that an
    // importer's output changed. Recompute readiness rather than trust stale
    // flags or reject the whole catalog. No GH solving or rendering occurs.
    var mapping=FractScenes.Read(FractDocument.Decode(bytes,entry.Path),catalog.SharedDirectory);
    var blocked=mapping.Issues.Where(i=>i.Blocking).ToArray();
    bool formulaRoot=blocked.Any(i=>i.Key=="hybrid_fractal_enable"||i.Key.Length==9&&i.Key.StartsWith("formula_",StringComparison.Ordinal)&&i.Key[8] is >= '1' and <= '9');
    bool Deferred(FractMappingIssue issue)=>formulaRoot&&(issue.Section.StartsWith("fractal_",StringComparison.Ordinal)||issue.Key=="N");
    var roots=blocked.Where(i=>!Deferred(i)).Select(i=>i.Section+"/"+i.Key+": "+i.Message).Distinct(StringComparer.Ordinal).ToArray();
    entries.Add(entry with{Ready=mapping.CanRender,PrimaryRoots=roots,DeferredCount=blocked.Count(Deferred),MissingImageWarnings=mapping.Issues.Where(i=>i.Section=="missing-image").Select(i=>i.Key+": "+i.Message).ToArray()});
   }
   catch(Exception e) when(e is ArgumentException or InvalidOperationException or FormatException or OverflowException or NotSupportedException)
   {
    throw new InvalidDataException("Cannot revalidate Fract source: "+entry.Path+"; "+e.Message,e);
   }
  }
  return catalog with{CoreSha256=current,Entries=entries.OrderBy(x=>x.Index).ToArray(),RevalidatedForCurrentCore=revalidate};
 }
}
