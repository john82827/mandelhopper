// SPDX-License-Identifier: GPL-3.0-or-later
// 直接在 GH_Archive 的 chunk 層讀寫字串（不實例化元件，其他資料逐位元保留）。
// 內嵌的子文件（例如 Cluster 的 ClusterDocument 位元組陣列）也會遞迴進去，路徑寫成 <chunk 路徑>/<項目名稱>#Archive/...。
//   GhFileUpgrade --strings <file.gh> --out <strings.tsv>
//       列出每個字串項目：chunk 路徑、項目名稱、索引、值（\t \n \r \\ 跳脫）。
//   GhFileUpgrade --set-strings <file.gh> --map <map.tsv> --out <new.gh>
//       map.tsv 每行：chunk 路徑 \t 項目名稱 \t 索引 \t 原值 \t 新值；原值必須相符才替換，不符就整個不寫檔。
using GH_IO.Serialization;
using GH_IO.Types;

static class ArchiveStrings
{
    const string Nested = "#Archive";

    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");
    static string Unesc(string s)
    {
        var b = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 == s.Length) { b.Append(s[i]); continue; }
            char c = s[++i];
            b.Append(c switch { 't' => '\t', 'n' => '\n', 'r' => '\r', _ => c });
        }
        return b.ToString();
    }

    /// <summary>位元組陣列若本身是 GH_Archive（Cluster 文件等）就讀出來，否則傳回 null。</summary>
    static GH_Archive? NestedArchive(GH_Item item)
    {
        if (item.Type != GH_Types.gh_bytearray || item._bytearray is not { Length: > 16 } bytes) return null;
        try
        {
            var archive = new GH_Archive();
            return archive.Deserialize_Binary(bytes) ? archive : null;
        }
        catch (Exception) { return null; }
    }

    sealed record Node(string Path, GH_Chunk Chunk, Action? Commit);

    /// <summary>列出所有 chunk（含內嵌子文件）；子文件被修改後呼叫 Commit 把它序列化回父項目。</summary>
    static IEnumerable<Node> Walk(GH_Chunk chunk, string path, Action? commit)
    {
        yield return new Node(path, chunk, commit);
        foreach (var item in chunk.Items.ToArray())
        {
            if (NestedArchive(item) is not { } nested) continue;
            string name = item.Name; int index = item.Index;
            Action save = () => { chunk.RemoveItem(name, index); chunk.SetByteArray(name, index, nested.Serialize_Binary()); commit?.Invoke(); };
            foreach (var x in Walk((GH_Chunk)nested.GetRootNode, $"{path}/{name}[{index}]{Nested}", save)) yield return x;
        }
        foreach (var child in chunk.Chunks)
            foreach (var x in Walk((GH_Chunk)child, path + "/" + child.Name + "[" + child.Index + "]", commit))
                yield return x;
    }

    static GH_Archive Read(string file)
    {
        var archive = new GH_Archive();
        if (!archive.ReadFromFile(file)) throw new InvalidDataException("無法讀取 GH 檔：" + file);
        return archive;
    }

    public static int Dump(string file, string output)
    {
        var archive = Read(file);
        var lines = new List<string>();
        foreach (var node in Walk((GH_Chunk)archive.GetRootNode, "Root", null))
            foreach (var item in node.Chunk.Items)
                if (item.Type == GH_Types.gh_string)
                    lines.Add($"{node.Path}\t{item.Name}\t{item.Index}\t{Esc(item._string)}");
        File.WriteAllLines(output, lines, new System.Text.UTF8Encoding(false));
        Console.WriteLine($"字串項目 {lines.Count} 個 → {output}");
        return 0;
    }

    public static int Apply(string file, string map, string output)
    {
        if (output.Length == 0 || File.Exists(output)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var archive = Read(file);
        var nodes = Walk((GH_Chunk)archive.GetRootNode, "Root", null).ToDictionary(x => x.Path);
        int done = 0, bad = 0;
        var dirty = new List<Node>();
        foreach (var line in File.ReadAllLines(map).Where(l => l.Length > 0 && !l.StartsWith('#')))
        {
            var f = line.Split('\t');
            if (f.Length != 5) { Console.WriteLine("格式錯誤：" + line); bad++; continue; }
            if (!nodes.TryGetValue(f[0], out var node)) { Console.WriteLine("找不到 chunk：" + f[0]); bad++; continue; }
            int index = int.Parse(f[2]);
            var item = node.Chunk.FindItem(f[1], index);
            if (item is null || item.Type != GH_Types.gh_string) { Console.WriteLine($"找不到字串項目：{f[0]} {f[1]}[{index}]"); bad++; continue; }
            string old = Unesc(f[3]);
            if (item._string != old) { Console.WriteLine($"原值不符：{f[0]} {f[1]}[{index}]"); bad++; continue; }
            node.Chunk.RemoveItem(f[1], index); node.Chunk.SetString(f[1], index, Unesc(f[4]));
            if (node.Commit is not null && !dirty.Contains(node)) dirty.Add(node);
            done++;
        }
        if (bad > 0) { Console.WriteLine($"{bad} 行無法套用，不寫檔。"); return 1; }
        // 由最深的子文件往外序列化，父文件才會拿到更新後的位元組
        foreach (var node in dirty.OrderByDescending(n => n.Path.Split(Nested).Length)) node.Commit!();
        if (!archive.WriteToFile(output, false, false)) { Console.WriteLine("寫檔失敗"); return 1; }
        Console.WriteLine($"替換 {done} 個字串（內嵌子文件 {dirty.Count} 個 chunk）→ {output}");
        return 0;
    }
}
