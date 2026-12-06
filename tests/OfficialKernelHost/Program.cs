// SPDX-License-Identifier: GPL-3.0-or-later
// API checks for Mandelhopper.OfficialKernel.Native.dll (phase 1 of
// docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md). CPU only: no OpenCL device is used.
//
//   OfficialKernelHost --out <dir> [--examples <folder>] [--only <substring>]
//
// 1. ABI/contract exports.
// 2. Every example .fract through mh_ok_create at 320x180: success, time, output sizes,
//    build-option set (structure), repeatability (second create must be byte-identical).
// 3. Concurrent creates from several threads (serialized inside; results must match).
// 4. Invalid input is rejected with a message, never a crash.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

static class Native
{
    const string Dll = "Mandelhopper.OfficialKernel.Native.dll";
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mh_ok_abi();
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr mh_ok_contract();
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mh_ok_create(byte[]? settings, byte[]? sharedDir, int width, int height, byte[] error, int capacity);
    public static string Text(byte[] error) { int n = Array.IndexOf(error, (byte)0); return Encoding.UTF8.GetString(error, 0, n < 0 ? error.Length : n); }
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void mh_ok_destroy(IntPtr h);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mh_ok_get(IntPtr h, int what, byte[]? buffer, int capacity);
    public static byte[] Get(IntPtr h, int what) { int n = mh_ok_get(h, what, null, 0); var b = new byte[Math.Max(n, 0)]; if (n > 0) mh_ok_get(h, what, b, n); return b; }
    public static byte[] Z(string s) => Encoding.UTF8.GetBytes(s + "\0");
}

static class Program
{
    sealed record Item(string Example, bool Ok, string? Error, double Ms, int SourceChars, int Constants, int Dynamic, int Textures, string Options, string Digest, bool Repeatable);

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string Opt(string n, string d) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : d; }
        string vendor = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../mandelhopper/vendor/mandelbulber2/mandelbulber2"));
        string shared = vendor.Replace('\\', '/') + "/";
        string examples = Opt("--examples", Path.Combine(vendor, "deploy/share/mandelbulber2/examples"));
        string output = Path.GetFullPath(Opt("--out", "official-kernel-host-check"));
        string? only = args.Contains("--only") ? Opt("--only", "") : null;
        Directory.CreateDirectory(output);
        int failures = 0;
        void Check(bool condition, string what) { Console.WriteLine((condition ? "通過 " : "失敗 ") + what); if (!condition) failures++; }

        // 1. exports
        int abi = Native.mh_ok_abi(); string contract = Marshal.PtrToStringUTF8(Native.mh_ok_contract()) ?? "";
        Check(abi == 10, $"ABI 版本 {abi}");
        Check(contract.StartsWith("mandelhopper-official-kernel/1 upstream 2.34 "), "合約 " + contract);

        // 4. invalid input
        var err = new byte[4096];
        Check(Native.mh_ok_create(null, Native.Z(shared), 320, 180, err, err.Length) == IntPtr.Zero && err[0] != 0, "空的設定文字被拒絕：" + Native.Text(err));
        Array.Clear(err);
        Check(Native.mh_ok_create(Native.Z("not a settings file"), Native.Z(shared), 320, 180, err, err.Length) == IntPtr.Zero && err[0] != 0, "無效文字被拒絕：" + Native.Text(err));
        Array.Clear(err);
        Check(Native.mh_ok_create(Native.Z("x"), Native.Z(shared), 1, 180, err, err.Length) == IntPtr.Zero && err[0] != 0, "錯誤尺寸被拒絕：" + Native.Text(err));

        // 2. every example
        var files = Directory.GetFiles(examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Where(f => only is null || f.Contains(only, StringComparison.OrdinalIgnoreCase)).ToArray();
        var items = new List<Item>();
        var total = Stopwatch.StartNew();
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(examples, file).Replace('\\', '/');
            string text = File.ReadAllText(file);
            var first = Create(text, shared);
            Item item;
            if (first.Error is not null) item = new(rel, false, first.Error, first.Ms, 0, 0, 0, 0, "", "", false);
            else
            {
                var second = Create(text, shared);
                item = new(rel, true, null, first.Ms, first.Source, first.Constants, first.Dynamic, first.Textures, first.Options, first.Digest, second.Digest == first.Digest);
            }
            items.Add(item);
            if (!item.Ok) Console.WriteLine($"  建立失敗：{rel}：{item.Error}");
            else if (!item.Repeatable) { Console.WriteLine($"  無法逐位元重現：{rel}：不同的輸出項目 {DifferingParts(text, shared)}"); }
        }
        int ok = items.Count(i => i.Ok), repeatable = items.Count(i => i.Repeatable);
        Check(ok == items.Count, $"範例準備成功 {ok}/{items.Count}，共 {total.Elapsed.TotalSeconds:0.0} 秒（中位數 {Median(items.Where(i => i.Ok).Select(i => i.Ms)):0} ms）");
        Check(repeatable == ok, $"可逐位元重現（第二次建立結果完全相同）{repeatable}/{ok}");
        var structures = items.Where(i => i.Ok).GroupBy(i => i.Options).OrderByDescending(g => g.Count()).ToArray();
        Console.WriteLine($"不同的 kernel 結構（編譯參數組合）：{structures.Length} 種；最常見的 10 種涵蓋 {structures.Take(10).Sum(g => g.Count())} 個範例");

        // 3. concurrency
        if (items.FirstOrDefault(i => i.Ok) is { } sample)
        {
            string text = File.ReadAllText(Path.Combine(examples, sample.Example));
            var results = new string[8];
            Parallel.For(0, results.Length, k => results[k] = Create(text, shared).Digest);
            Check(results.All(r => r == sample.Digest), "8 個執行緒同時建立，結果完全相同");
        }

        File.WriteAllText(Path.Combine(output, "examples.json"), JsonSerializer.Serialize(new { abi, contract, items }, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllLines(Path.Combine(output, "structures.txt"), structures.Select(g => $"{g.Count(),4}  {g.Key.Replace("-w -cl-single-precision-constant -cl-denorms-are-zero -cl-mad-enable -cl-fast-relaxed-math -DOPENCL_KERNEL_CODE", "").Trim()}"));
        Console.WriteLine(failures == 0 ? "全部檢查通過" : $"{failures} 項檢查失敗");
        return failures == 0 ? 0 : 1;
    }

    record Created(string? Error, double Ms, int Source, int Constants, int Dynamic, int Textures, string Options, string Digest);

    static Created Create(string text, string shared)
    {
        var err = new byte[4096]; var clock = Stopwatch.StartNew();
        IntPtr h = Native.mh_ok_create(Native.Z(text), Native.Z(shared), 320, 180, err, err.Length);
        double ms = clock.Elapsed.TotalMilliseconds;
        if (h == IntPtr.Zero) return new(Native.Text(err), ms, 0, 0, 0, 0, "", "");
        try
        {
            var parts = Enumerable.Range(0, 9).Where(w => w != 6 && w != 9).Select(w => Native.Get(h, w)).ToArray();
            using var sha = SHA256.Create();
            foreach (var p in parts) { sha.TransformBlock(BitConverter.GetBytes(p.Length), 0, 4, null, 0); sha.TransformBlock(p, 0, p.Length, null, 0); }
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return new(null, ms, parts[0].Length, parts[2].Length, parts[3].Length, parts[4].Length, Encoding.UTF8.GetString(parts[1]), Convert.ToHexString(sha.Hash!));
        }
        finally { Native.mh_ok_destroy(h); }
    }

    // Which 'what' outputs differ between two creates, and the first differing byte offset of each.
    static string DifferingParts(string text, string shared)
    {
        byte[][] Parts() { var err = new byte[4096]; IntPtr h = Native.mh_ok_create(Native.Z(text), Native.Z(shared), 320, 180, err, err.Length); try { return Enumerable.Range(0, 9).Select(w => Native.Get(h, w)).ToArray(); } finally { Native.mh_ok_destroy(h); } }
        var a = Parts(); var b = Parts(); var list = new List<string>();
        for (int w = 0; w < a.Length; w++) { if (a[w].AsSpan().SequenceEqual(b[w])) continue; int k = 0; while (k < Math.Min(a[w].Length, b[w].Length) && a[w][k] == b[w][k]) k++; list.Add($"{w}@{k}(len {a[w].Length}/{b[w].Length}) a={BitConverter.ToString(a[w], k & ~3, Math.Min(16, a[w].Length - (k & ~3)))} b={BitConverter.ToString(b[w], k & ~3, Math.Min(16, b[w].Length - (k & ~3)))} n={Enumerable.Range(0, a[w].Length).Count(i => a[w][i] != b[w][i])}"); }
        return string.Join(" ", list);
    }
    static double Median(IEnumerable<double> v) { var a = v.OrderBy(x => x).ToArray(); return a.Length == 0 ? 0 : a[a.Length / 2]; }
}
