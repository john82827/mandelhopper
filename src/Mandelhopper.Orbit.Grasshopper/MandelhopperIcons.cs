// SPDX-License-Identifier: GPL-3.0-or-later
// 元件 icon（tools/Icons/icons.py 產生的 24px 圖集＋索引，內嵌資源）。鍵：「分類/面板|名稱」；Cluster 用「02 Clusters|名稱」。
using System.Drawing;
using System.Reflection;
using System.Text.Json;
using Grasshopper.Kernel;

namespace Mandelhopper.Orbit.Grasshopper;

public static class MandelhopperIcons
{
    static readonly object gate = new();
    static Bitmap? atlas;
    static Dictionary<string, int>? index;
    static int columns = 32, size = 24;
    static readonly Dictionary<int, Bitmap> cache = new();

    /// <summary>元件的 icon；沒有對應時傳回 null（GH 預設圖示）。</summary>
    public static Bitmap? For(IGH_DocumentObject obj) => ForKey(obj.Category + "/" + obj.SubCategory + "|" + obj.Name);

    /// <summary>資料型別參數（多半隱藏，但會出現在畫布上）的 icon：同主題圖示加「P」下標，鍵後綴 #param，避免和同名元件共用。</summary>
    public static Bitmap? ForParam(IGH_DocumentObject obj) => ForKey(obj.Category + "/" + obj.SubCategory + "|" + obj.Name + "#param");

    public static Bitmap? ForKey(string key)
    {
        lock (gate)
        {
            if (index is null) Load();
            if (atlas is null || index is null || !index.TryGetValue(key, out int i)) return null;
            if (cache.TryGetValue(i, out var hit)) return hit;
            var bmp = atlas.Clone(new Rectangle(i % columns * size, i / columns * size, size, size), atlas.PixelFormat);
            cache[i] = bmp;
            return bmp;
        }
    }

    static void Load()
    {
        index = new Dictionary<string, int>(StringComparer.Ordinal);
        var asm = Assembly.GetExecutingAssembly();
        using var png = asm.GetManifestResourceStream("Mandelhopper.Icons.png");
        using var json = asm.GetManifestResourceStream("Mandelhopper.Icons.json");
        if (png is null || json is null) return;
        atlas = new Bitmap(png);
        using var doc = JsonDocument.Parse(json);
        columns = doc.RootElement.GetProperty("columns").GetInt32();
        size = doc.RootElement.GetProperty("size").GetInt32();
        foreach (var p in doc.RootElement.GetProperty("icons").EnumerateObject()) index[p.Name] = p.Value.GetInt32();
    }
}
