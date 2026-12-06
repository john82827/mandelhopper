// SPDX-License-Identifier: GPL-3.0-or-later
// 公式 UI 以外的參數（docs/FORMULA_COMPONENTS_0.3.77b3.md 第 8 節）：範例檔常在 fractal_N 留著不在該公式原版 UI 上的值
// （多半是同一欄位以前選過的其他公式留下的）。原版仍把它們放進常數緩衝區，但公式不讀。
// 使用者決定（2026-11-26）：以 NVIDIA 影像證明沒有作用後捨去（改回原版預設）；證明不了的才保留為公式元件的額外參數。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Mandelhopper.Core;

public static class OfficialFormulaExtraParameters
{
    /// <summary>各欄位中不在該公式原版 UI 上、且不是原版預設的參數（section、key、value）。</summary>
    public static IReadOnlyList<(string Section, string Key, string Value)> Find(FractDocument normalized)
    {
        var list = new List<(string, string, string)>();
        for (int i = 1; i <= 9; i++)
        {
            // 檔案沒寫出 formula_N 時是原版預設（formula_1 = Mandelbulb）：殘留參數一樣要處理（0.3.77-beta.21）
            var raw = normalized.Find("main_parameters", "formula_" + i)?.Value ?? FractSchema.Default("main_parameters", "formula_" + i);
            if (raw is null || !int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || OfficialFormulaCatalog.Find(id) is not { } d) continue;
            string section = "fractal_" + i;
            foreach (var e in normalized.Entries.Where(e => e.Section == section).GroupBy(e => e.Key).Select(g => g.Last()))
            {
                if (e.Key == "formula_code" || d.Inputs.Any(x => x.Key == e.Key)) continue;
                if (FractSchema.Spec(section, e.Key) is null || FractSchema.IsDefault(e)) continue;
                list.Add((section, e.Key, e.Value));
            }
        }
        return list;
    }

    /// <summary>把匯入器正規化後的參數寫成文件（舊版檔的名稱轉換已完成）。</summary>
    public static FractDocument Normalize(FractDocument document, string sharedDirectory = "")
    {
        var scene = FractScenes.Read(document, sharedDirectory, true);
        var d = new FractDocument(FractScenes.Header, document.SourcePath);
        foreach (var p in scene.Model!.Parameters) d = d.Set(p.Section, p.Key, p.Value);
        return d;
    }

    /// <summary>把公式 UI 以外的參數改回原版預設；keep 中的 key（section/key）保留。</summary>
    public static FractDocument Drop(FractDocument normalized, out List<string> dropped, ISet<string>? keep = null)
    {
        dropped = new List<string>();
        foreach (var (section, key, _) in Find(normalized))
        {
            if (keep is not null && keep.Contains(section + "/" + key)) continue;
            normalized = normalized.Set(section, key, FractSchema.Default(section, key)!);
            dropped.Add(section + "/" + key);
        }
        return normalized;
    }
}
