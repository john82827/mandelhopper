// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Mandelhopper.Core;

/// <summary>
/// 1.0.0：狀態與錯誤訊息的雙語片段。訊息內部用 <see cref="T"/> 標記成 ⟦English‖中文⟧，可以任意串接；
/// 輸出到 GH（Status／Info 輸出、執行訊息）前由 <see cref="Format"/> 整理成「英文全文、空一行、中文全文」，
/// 不會一句英文一句中文交錯。沒有標記的文字原樣傳回。
/// Bilingual message fragments: build messages with <see cref="T"/> and call <see cref="Format"/> at the output boundary to get
/// the whole English text, a blank line, then the whole Chinese text.
/// </summary>
public static class Bilingual
{
	public const char Open = '⟦', Separator = '‖', Close = '⟧';
	static readonly Regex Pair = new("⟦([^⟦⟧‖]*)‖([^⟦⟧]*?)⟧", RegexOptions.Compiled);

	/// <summary>標記一個雙語片段（英文、中文）。</summary>
	public static string T(string en, string zh) => Open + en + Separator + zh + Close;

	public static bool HasMarkers(string? text) => text is not null && text.IndexOf(Open) >= 0;

	/// <summary>只取英文（標記換成英文部分）。</summary>
	public static string English(string? text) => Replace(text, 1);

	/// <summary>只取中文（標記換成中文部分）。</summary>
	public static string Chinese(string? text) => Replace(text, 2);

	/// <summary>舊的同行格式「English / 中文」（Viewport Progress、紀錄檔等維持原樣的地方用）。</summary>
	public static string Inline(string? text)
	{
		if (string.IsNullOrEmpty(text) || !HasMarkers(text)) return text ?? "";
		string s = text;
		for (int i = 0; i < 8 && HasMarkers(s); i++) s = Pair.Replace(s, m => m.Groups[1].Value + " / " + m.Groups[2].Value);
		return s;
	}

	static string Replace(string? text, int group)
	{
		if (string.IsNullOrEmpty(text) || !HasMarkers(text)) return text ?? "";
		string s = text;
		for (int i = 0; i < 8 && HasMarkers(s); i++) s = Pair.Replace(s, m => m.Groups[group].Value);
		return s;
	}

	/// <summary>
	/// 英文全文、空一行、中文全文。中文段只放含雙語片段的行（純英文的行只在英文段出現一次）。沒有標記時原樣傳回。
	/// English block, blank line, Chinese block. Lines without bilingual fragments appear only in the English block.
	/// </summary>
	public static string Format(string? text)
	{
		if (string.IsNullOrEmpty(text) || !HasMarkers(text)) return text ?? "";
		string en = English(text);
		var zh = new List<string>();
		foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
			if (HasMarkers(line)) zh.Add(Chinese(line));
		string chinese = string.Join("\n", zh).Trim();
		if (chinese.Length == 0 || chinese == en.Trim()) return en;
		return en.TrimEnd() + "\n\n" + chinese;
	}
}
