// SPDX-License-Identifier: GPL-3.0-or-later
// 3dm 檔中可能帶路徑或說明文字的項目（唯讀列出；--3dm-clean 另存清理後的新檔）。
//   GhFileUpgrade --3dm-strings <file.3dm>
//   GhFileUpgrade --3dm-clean <file.3dm> --out <new.3dm>    清除備註中的個人路徑、材質／貼圖的絕對路徑改為只留檔名、移除文件使用者文字中的路徑
using Rhino.FileIO;

static class Rhino3dmStrings
{
    static bool Personal(string? s) => s is { Length: > 0 } && (System.Text.RegularExpressions.Regex.IsMatch(s, @"[A-Za-z]:[\\/]|\\\\|/Users/|/home/|OneDrive|桌面|Desktop", System.Text.RegularExpressions.RegexOptions.IgnoreCase) || s.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase));

    public static int Dump(string path)
    {
        var f = File3dm.Read(path) ?? throw new InvalidDataException("無法讀取 3dm：" + path);
        void P(string kind, string? value) { if (!string.IsNullOrEmpty(value)) Console.WriteLine($"{kind}\t{(Personal(value) ? "【路徑】" : "")}{value.Replace("\r", "\\r").Replace("\n", "\\n")}"); }
        P("Notes", f.Notes?.Notes);
        P("ApplicationName", f.ApplicationName); P("ApplicationUrl", f.ApplicationUrl); P("ApplicationDetails", f.ApplicationDetails);
        P("CreatedBy", f.CreatedBy); P("LastEditedBy", f.LastEditedBy);
        foreach (var k in f.Strings.GetSectionNames() ?? Array.Empty<string>()) P("DocStringSection", k);
        for (int i = 0; i < f.Strings.Count; i++) P("DocString " + f.Strings.GetKey(i), f.Strings.GetValue(i));
        foreach (var l in f.AllLayers) P("Layer", l.FullPath);
        foreach (var v in f.AllNamedViews) P("NamedView", v.Name);
        foreach (var m in f.AllMaterials) { P("Material", m.Name); foreach (var t in m.GetTextures()) P("  Texture", t.FileReference?.FullPath ?? t.FileName); }
        foreach (var d in f.AllInstanceDefinitions) { P("Block", d.Name); P("  BlockSource", d.SourceArchive); }
        foreach (var o in f.Objects)
        {
            Console.WriteLine($"Object	{o.Geometry?.ObjectType}	{o.Geometry?.GetBoundingBox(true)}	layer {o.Attributes.LayerIndex}	name '{o.Attributes.Name}'	userdata {o.Geometry?.UserData.Count}");
            foreach (string key in o.Attributes.GetUserStrings().AllKeys) P("  UserText " + key, o.Attributes.GetUserString(key));
            if (o.Geometry is Rhino.Geometry.TextEntity t) P("  Text", t.PlainText);
        }
        Console.WriteLine($"單位 {f.Settings.ModelUnitSystem}，絕對公差 {f.Settings.ModelAbsoluteTolerance}，外掛資料 {f.PlugInData.Count}");
        Console.WriteLine($"物件 {f.Objects.Count}、圖層 {f.AllLayers.Count}、材質 {f.AllMaterials.Count}、具名視圖 {f.AllNamedViews.Count}");
        return 0;
    }

    public static int Clean(string path, string output)
    {
        if (output.Length == 0 || File.Exists(output)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var f = File3dm.Read(path) ?? throw new InvalidDataException("無法讀取 3dm：" + path);
        int changed = 0;
        if (Personal(f.Notes?.Notes)) { f.Notes.Notes = ""; changed++; }
        foreach (var m in f.AllMaterials)
            foreach (var t in m.GetTextures())
                if (Personal(t.FileName)) { t.FileName = Path.GetFileName(t.FileName); changed++; }
        for (int i = f.Strings.Count - 1; i >= 0; i--)
            if (Personal(f.Strings.GetValue(i))) { f.Strings.Delete(f.Strings.GetKey(i)); changed++; }
        foreach (var o in f.Objects)
            foreach (string key in o.Attributes.GetUserStrings().AllKeys)
                if (Personal(o.Attributes.GetUserString(key))) { o.Attributes.SetUserString(key, null); changed++; }
        // 檔案屬性的建立者／最後編輯者是 Windows 使用者名稱；RhinoCommon 只有唯讀屬性，用內部的 ONX_Model_SetString 改成中性名稱
        var unsafeMethods = typeof(File3dm).Assembly.GetType("UnsafeNativeMethods")!;
        var setString = unsafeMethods.GetMethod("ONX_Model_SetString", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!;
        var pointer = (IntPtr)typeof(File3dm).GetMethod("NonConstPointer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!.Invoke(f, null)!;
        Console.WriteLine("ONX_Model_SetString：" + string.Join(", ", setString.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name)));
        foreach (int which in new[] { 3, 4 }) setString.Invoke(null, new object[] { pointer, which, "Mandelhopper" });
        changed += 2;
        if (!f.Write(output, new File3dmWriteOptions { Version = 8 })) { Console.WriteLine("寫檔失敗"); return 1; }
        Console.WriteLine($"清理 {changed} 項 → {output}");
        return 0;
    }

    /// <summary>另建最小的新 3dm：只搬單位與公差、圖層、物件（保留物件 ID）、視窗與具名視圖；不帶外掛資料、渲染內容與任何本機路徑。</summary>
    public static int Minimal(string path, string output)
    {
        if (output.Length == 0 || File.Exists(output)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var src = File3dm.Read(path) ?? throw new InvalidDataException("無法讀取 3dm：" + path);
        var dst = new File3dm();
        dst.Settings.ModelUnitSystem = src.Settings.ModelUnitSystem;
        dst.Settings.ModelAbsoluteTolerance = src.Settings.ModelAbsoluteTolerance;
        dst.Settings.ModelAngleToleranceRadians = src.Settings.ModelAngleToleranceRadians;
        dst.Settings.ModelRelativeTolerance = src.Settings.ModelRelativeTolerance;
        dst.Settings.PageUnitSystem = src.Settings.PageUnitSystem;
        var srcList = new List<File3dmObject>(); foreach (var o in src.Objects) srcList.Add(o);
        var srcIds = srcList.Select(o => o.Attributes.ObjectId).OrderBy(g => g).ToArray();
        foreach (var layer in src.AllLayers) dst.AllLayers.Add(layer);
        foreach (var o in srcList) dst.Objects.Add(o.Geometry.Duplicate(), o.Attributes.Duplicate());
        // RhinoCommon 的 File3dm 會把第一次取用的視窗表快取給 AllViews 與 AllNamedViews 共用，
        // 所以每個 File3dm 實例只碰其中一張表：具名視圖放在這一份，視窗在第二段寫入時另外加。
        static string Names(IEnumerable<Rhino.DocObjects.ViewInfo> vs) => string.Join(",", vs.Select(v => v.Name));
        string namedViews;
        using (var srcNamed = File3dm.Read(path)!) { foreach (var v in srcNamed.AllNamedViews) dst.AllNamedViews.Add(v); namedViews = Names(srcNamed.AllNamedViews); }
        string views = Names(src.AllViews);
        // 新模型第一次寫檔會把作者重設成 Windows 使用者名稱：先寫暫存檔、讀回，再改作者後寫正式檔
        string temp = output + ".tmp.3dm";
        if (!dst.Write(temp, new File3dmWriteOptions { Version = 8 })) { Console.WriteLine("寫暫存檔失敗"); return 1; }
        var staged = File3dm.Read(temp) ?? throw new InvalidDataException("無法讀回暫存檔");
        foreach (var v in src.AllViews) staged.AllViews.Add(v);
        var unsafeMethods = typeof(File3dm).Assembly.GetType("UnsafeNativeMethods")!;
        var setString = unsafeMethods.GetMethod("ONX_Model_SetString", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!;
        var pointer = (IntPtr)typeof(File3dm).GetMethod("NonConstPointer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!.Invoke(staged, null)!;
        foreach (int which in new[] { 3, 4 }) setString.Invoke(null, new object[] { pointer, which, "Mandelhopper" });
        bool ok = staged.Write(output, new File3dmWriteOptions { Version = 8 });
        staged.Dispose(); File.Delete(temp);
        if (!ok) { Console.WriteLine("寫檔失敗"); return 1; }
        var back = File3dm.Read(output)!;
        var backList = new List<File3dmObject>(); foreach (var o in back.Objects) backList.Add(o);
        bool idsKept = srcIds.SequenceEqual(backList.Select(o => o.Attributes.ObjectId).OrderBy(g => g));
        string backViews = Names(back.AllViews);
        string backNamed; using (var b2 = File3dm.Read(output)!) backNamed = Names(b2.AllNamedViews);
        bool viewsKept = backViews == views && backNamed == namedViews;
        Console.WriteLine($"視窗 [{backViews}]、具名視圖 [{backNamed}]（保留 {viewsKept}）");
        Console.WriteLine($"新 3dm：物件 {back.Objects.Count}（ID 保留 {idsKept}）、圖層 {back.AllLayers.Count}、外掛資料 {back.PlugInData.Count}、建立者 {back.CreatedBy}／{back.LastEditedBy} → {output}");
        return idsKept && viewsKept ? 0 : 1;
    }
}
