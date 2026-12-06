// SPDX-License-Identifier: GPL-3.0-or-later
// 原版 kernel 的圖片貼圖：原生主機端以靜態 Qt 讀檔，只內建 PNG（與原版自己的 HDR／16 位元載入器），沒有 JPEG 等外掛。
// 在交給主機前，把參數表裡的貼圖路徑（$SHARED_DIR 或絕對路徑）解析成實際檔案；JPEG／BMP／GIF／TIFF 用 Windows 解碼器
// 轉成 8 位元 PNG 快取（%LOCALAPPDATA%/Mandelhopper/TextureCache，依來源路徑、大小與修改時間命名），路徑改成快取檔。
// 原版的 cTexture 也是把 QImage 轉成 RGB888，所以 8 位元 PNG 與原版讀 JPEG 得到的像素相同。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Mandelhopper.Backends.OpenCl;

internal static class OfficialTextureFiles
{
    static readonly Regex Key = new(@"^((?:mat\d+_)?file_\w*texture|file_background|file_envmap|file_lightmap|light\d+_file_texture) (.*);\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
    static readonly string[] Native = { ".png", ".hdr", ".pic" };
    static readonly object gate = new();

    /// <summary>.fract 文字中的貼圖路徑改成原生主機能讀的檔案。找不到的檔案保持原樣（原版會回報缺少貼圖）。</summary>
    internal static string Rewrite(string fractText, string shared)
    {
        return Key.Replace(fractText, m =>
        {
            string value = m.Groups[2].Value.Trim();
            string? path = Resolve(value, shared);
            if (path is null) return m.Value;
            string usable = Native.Contains(Path.GetExtension(path).ToLowerInvariant()) ? path : Converted(path) ?? path;
            return m.Groups[1].Value + " " + usable.Replace('\\', '/') + ";";
        });
    }

    static readonly Regex Uses = new(@"^(?:mat\d+_use_\w*texture|textured_background|env_mapping_enable|ambient_occlusion_enabled|light\d+_enabled) true;", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>場景可能用到圖片貼圖（材質貼圖、背景、環境、AO 光照、光源投影貼圖）。</summary>
    internal static bool UsesTextures(string fractText) => Uses.IsMatch(fractText);

    /// <summary>完整參數表（原版 formatFullText，每個貼圖路徑都寫出）：Preview／Capture 合成的表都是；.fract 檔通常只寫改過的值。</summary>
    internal static bool IsComplete(string fractText) => fractText.Contains("\nfile_envmap ", StringComparison.Ordinal) && fractText.Contains("\nfile_lightmap ", StringComparison.Ordinal);

    static string? Resolve(string value, string shared)
    {
        if (value.Length == 0) return null;
        var candidates = new List<string>();
        if (value.StartsWith("$SHARED_DIR", StringComparison.Ordinal))
        {
            string rel = value["$SHARED_DIR".Length..].TrimStart('/', '\\');
            candidates.Add(Path.Combine(shared, rel));
            // 開發環境：共用資料夾是上游原始碼根目錄，貼圖在 deploy/share/mandelbulber2/
            candidates.Add(Path.Combine(shared, "deploy", "share", "mandelbulber2", rel));
        }
        else
        {
            candidates.Add(value);
            string name = Path.GetFileName(value);
            candidates.Add(Path.Combine(shared, "textures", name));
            candidates.Add(Path.Combine(shared, "deploy", "share", "mandelbulber2", "textures", name));
        }
        return candidates.FirstOrDefault(File.Exists);
    }

    static string? Converted(string source)
    {
        try
        {
            var info = new FileInfo(source);
            string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(source) + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks)))[..32];
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mandelhopper", "TextureCache");
            string target = Path.Combine(root, key + ".png");
            lock (gate)
            {
                if (File.Exists(target)) return target;
                Directory.CreateDirectory(root);
                using var image = Image.FromFile(source);
                using var rgb = new Bitmap(image.Width, image.Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(rgb)) { g.DrawImage(image, 0, 0, image.Width, image.Height); }
                string temp = target + ".tmp";
                rgb.Save(temp, ImageFormat.Png);
                File.Move(temp, target, true);
                return target;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OutOfMemoryException or ArgumentException or ExternalException) { return null; }
    }
}
