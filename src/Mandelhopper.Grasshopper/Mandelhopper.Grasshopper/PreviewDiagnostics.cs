using System;
using System.IO;
using System.Diagnostics;
namespace Mandelhopper.Grasshopper;

// Each transition is retained even when a failed Preview is replaced.
internal static class PreviewDiagnostics
{
 private static readonly object Gate = new();
 internal static string LogPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mandelhopper", "Logs", "preview-"+DateTime.Now.ToString("yyyyMMdd")+".log");
 internal static void Write(Guid component, string message)
 {
  try { lock(Gate) { Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!); File.AppendAllText(LogPath,$"{DateTimeOffset.Now:O} component={component} {message}{Environment.NewLine}"); } }
  catch(IOException) { } catch(UnauthorizedAccessException) { }
 }
 internal static double ElapsedMilliseconds(long timestamp) => (Stopwatch.GetTimestamp()-timestamp)*1000.0/Stopwatch.Frequency;
}
