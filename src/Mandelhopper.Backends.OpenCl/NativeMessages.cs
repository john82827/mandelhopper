// SPDX-License-Identifier: GPL-3.0-or-later
using System;

namespace Mandelhopper.Backends.OpenCl;

// 原生 DLL（Mandelhopper.OfficialKernel.Native）的錯誤訊息只有中文；這裡補上英文（英文在前），不重建原生 DLL。
// 上游原版程式傳回的英文訊息原樣保留。
internal static class NativeMessages
{
    static readonly (string Zh, string En)[] Known =
    {
        ("缺少設定文字或共用資料夾路徑", "Missing settings text or shared folder path"),
        ("影像尺寸必須在 2～65535 之間", "Image size must be between 2 and 65535"),
        ("無法辨識的設定文字（不是 .fract 格式）", "Unrecognized settings text (not .fract format)"),
        ("設定文字解析失敗", "Failed to parse settings text"),
        ("相機參數必須是有限數值", "Camera parameters must be finite numbers"),
        ("視角必須在 0～179 度之間", "Field of view must be between 0 and 179 degrees"),
        ("相機位置與目標點不可相同", "Camera position and target must differ"),
        ("無法建立自訂公式暫存資料夾：", "Cannot create the custom formula temporary folder: "),
        ("原生端發生未知例外", "Unknown native exception"),
        ("包圍盒計算結果不是有限數值", "Bounding box result is not finite"),
        ("影像緩衝配置失敗", "Failed to allocate the image buffer"),
        ("原生主機不支援：", "Not supported by the native host: "),
    };

    internal static string Bilingual(string message)
    {
        foreach (var (zh, en) in Known)
        {
            int at = message.IndexOf(zh, StringComparison.Ordinal);
            if (at < 0) continue;
            string rest = message[(at + zh.Length)..];
            return Mandelhopper.Core.Bilingual.T(message[..at] + en + rest, message);
        }
        return message;
    }
}
