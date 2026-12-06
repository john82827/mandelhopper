// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;

namespace Mandelhopper.Core;

/// <summary>
/// 1.0.0：輸出資料夾只在真正寫檔（出圖、匯出）時才建立；求解時只解析路徑，不建立資料夾。
/// 讀取、接續（Resume）用的資料夾不經過這裡，仍要求既有資料夾。
/// Output folders are created only when a capture or export actually writes; read/resume folders must still exist.
/// </summary>
public static class OutputFolder
{
	/// <summary>完整路徑但不存在時建立；失敗時不處理，交給呼叫端原本的檢查回報。回傳原路徑。</summary>
	public static string Prepare(string folder)
	{
		try
		{
			if (!string.IsNullOrWhiteSpace(folder) && Path.IsPathFullyQualified(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
		}
		return folder;
	}
}
