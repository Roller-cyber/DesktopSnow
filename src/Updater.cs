using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DesktopSnow
{
    internal sealed class UpdateInfo
    {
        public string Version { get; set; }
        public string DownloadUrl { get; set; }
        public string Sha256 { get; set; }
        public string ReleaseNotes { get; set; }
    }

    internal sealed class UpdateCheckResult
    {
        public bool HasSource { get; set; }
        public bool UpdateAvailable { get; set; }
        public string ErrorMessage { get; set; }
        public UpdateInfo Info { get; set; }
    }

    internal static class Updater
    {
        public const string CurrentVersion = "1.3.5";
        // Can be replaced automatically during CI builds via GitHub Actions
        public const string DefaultUpdateSource = "Roller-cyber/DesktopSnow";

        static Updater()
        {
            ConfigureTls();
        }

        private static void ConfigureTls()
        {
            try
            {
                // Tls12 (3072) + Tls13 (12288)
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072 | (SecurityProtocolType)12288;
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
            }
        }

        public static string ResolveFeedUrl(string source)
        {
            string s = (source ?? "").Trim();
            if (s.Length == 0) return "";

            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase))
            {
                // Convert github.com/owner/repo URL to releases API URL
                Match m = Regex.Match(s, @"^https?://github\.com/([^/]+)/([^/]+?)(?:\.git|/releases.*)?/?$", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    return "https://api.github.com/repos/" + m.Groups[1].Value + "/" + m.Groups[2].Value + "/releases/latest";
                }
                return s;
            }

            // Shorthand "owner/repo"
            if (Regex.IsMatch(s, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
            {
                return "https://api.github.com/repos/" + s + "/releases/latest";
            }

            return "";
        }

        public static bool IsSafeDownloadUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                   url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                   url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase);
        }

        public static int CompareVersions(string a, string b)
        {
            int[] pa = ParseVersionParts(a);
            int[] pb = ParseVersionParts(b);
            int len = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < len; i++)
            {
                int va = i < pa.Length ? pa[i] : 0;
                int vb = i < pb.Length ? pb[i] : 0;
                if (va != vb) return va.CompareTo(vb);
            }
            return 0;
        }

        private static int[] ParseVersionParts(string v)
        {
            if (string.IsNullOrEmpty(v)) return new[] { 0 };
            string clean = v.Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                clean = clean.Substring(1);
            int dash = clean.IndexOf('-');
            if (dash >= 0) clean = clean.Substring(0, dash);

            string[] segs = clean.Split('.');
            var list = new List<int>(segs.Length);
            for (int i = 0; i < segs.Length; i++)
            {
                int n;
                if (int.TryParse(segs[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                    list.Add(n);
                else
                    list.Add(0);
            }
            return list.Count > 0 ? list.ToArray() : new[] { 0 };
        }

        public static UpdateCheckResult CheckForUpdate(string source)
        {
            string feedUrl = ResolveFeedUrl(source);
            if (string.IsNullOrEmpty(feedUrl))
            {
                return new UpdateCheckResult
                {
                    HasSource = false,
                    UpdateAvailable = false,
                    ErrorMessage = "Не задан корректный HTTPS-источник обновлений (GitHub user/repo или URL version.json)."
                };
            }

            try
            {
                string json = DownloadString(feedUrl);
                UpdateInfo info = ParseReleasePayload(json);
                if (info == null || string.IsNullOrEmpty(info.Version) || string.IsNullOrEmpty(info.DownloadUrl))
                {
                    return new UpdateCheckResult
                    {
                        HasSource = true,
                        UpdateAvailable = false,
                        ErrorMessage = "Не удалось найти файл DesktopSnow.exe в ответе сервера."
                    };
                }

                if (!IsSafeDownloadUrl(info.DownloadUrl))
                {
                    return new UpdateCheckResult
                    {
                        HasSource = true,
                        UpdateAvailable = false,
                        ErrorMessage = "Небезопасный URL загрузки (требуется HTTPS)."
                    };
                }

                // If GitHub release provided a SHA256SUMS.txt asset, fetch checksum
                if (string.IsNullOrEmpty(info.Sha256))
                {
                    string sumsUrl = TryFindAssetUrl(json, "SHA256SUMS.txt");
                    if (!string.IsNullOrEmpty(sumsUrl) && IsSafeDownloadUrl(sumsUrl))
                    {
                        try
                        {
                            string sumsText = DownloadString(sumsUrl);
                            info.Sha256 = ExtractSha256ForFile(sumsText, "DesktopSnow.exe");
                        }
                        catch { }
                    }
                }

                bool newer = CompareVersions(info.Version, CurrentVersion) > 0;
                return new UpdateCheckResult
                {
                    HasSource = true,
                    UpdateAvailable = newer,
                    Info = info
                };
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult
                {
                    HasSource = true,
                    UpdateAvailable = false,
                    ErrorMessage = "Ошибка проверки: " + ex.Message
                };
            }
        }

        public static UpdateInfo ParseReleasePayload(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;

            // Format 1: Custom version.json
            string directVer = ExtractJsonString(json, "version");
            string directWinUrl = ExtractJsonString(json, "windowsUrl");
            if (!string.IsNullOrEmpty(directVer) && !string.IsNullOrEmpty(directWinUrl))
            {
                return new UpdateInfo
                {
                    Version = directVer.Trim(),
                    DownloadUrl = directWinUrl.Trim(),
                    Sha256 = (ExtractJsonString(json, "windowsSha256") ?? "").Trim(),
                    ReleaseNotes = UnescapeJsonString(ExtractJsonString(json, "notes") ?? "")
                };
            }

            // Format 2: GitHub Releases API JSON
            string tag = ExtractJsonString(json, "tag_name");
            string exeUrl = TryFindAssetUrl(json, "DesktopSnow.exe");
            if (!string.IsNullOrEmpty(tag) && !string.IsNullOrEmpty(exeUrl))
            {
                return new UpdateInfo
                {
                    Version = tag.Trim(),
                    DownloadUrl = exeUrl.Trim(),
                    Sha256 = "",
                    ReleaseNotes = UnescapeJsonString(ExtractJsonString(json, "body") ?? "")
                };
            }

            return null;
        }

        private static string TryFindAssetUrl(string json, string assetFileName)
        {
            string escapedName = Regex.Escape(assetFileName);
            MatchCollection urls = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
            foreach (Match m in urls)
            {
                string u = UnescapeJsonString(m.Groups[1].Value);
                if (u.EndsWith("/" + assetFileName, StringComparison.OrdinalIgnoreCase))
                    return u;
            }
            foreach (Match m in urls)
            {
                string u = UnescapeJsonString(m.Groups[1].Value);
                if (u.IndexOf(assetFileName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return u;
            }

            Match mNameFirst = Regex.Match(
                json,
                "\"name\"\\s*:\\s*\"" + escapedName + "\"[^\\{\\}]*?\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (mNameFirst.Success)
                return UnescapeJsonString(mNameFirst.Groups[1].Value);

            return null;
        }

        public static string ExtractSha256ForFile(string sumsContent, string fileName)
        {
            if (string.IsNullOrEmpty(sumsContent)) return "";
            string[] lines = sumsContent.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                Match m = Regex.Match(line.Trim(), @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                if (m.Success)
                {
                    string name = m.Groups[2].Value.Trim();
                    if (name.EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                        return m.Groups[1].Value.ToLowerInvariant();
                }
            }
            return "";
        }

        private static string ExtractJsonString(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        private static string UnescapeJsonString(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.Replace("\\/", "/")
                    .Replace("\\\"", "\"")
                    .Replace("\\r\\n", "\r\n")
                    .Replace("\\n", "\n")
                    .Replace("\\t", "\t")
                    .Replace("\\\\", "\\");
        }

        private static string DownloadString(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "DesktopSnow/" + CurrentVersion;
            req.Accept = "application/vnd.github+json, application/json";
            req.Timeout = 10000;
            req.ReadWriteTimeout = 10000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (Stream st = resp.GetResponseStream())
            using (var sr = new StreamReader(st, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        public static string DownloadAndVerifyUpdate(UpdateInfo info, Action<int> onProgress)
        {
            if (info == null || !IsSafeDownloadUrl(info.DownloadUrl))
                throw new InvalidOperationException("Некорректный адрес обновления.");

            string safeVer = Regex.Replace(info.Version ?? "new", @"[^A-Za-z0-9_.-]", "_");
            string tempExe = Path.Combine(Path.GetTempPath(), "DesktopSnow_update_" + safeVer + ".exe");
            if (File.Exists(tempExe))
            {
                try { File.Delete(tempExe); } catch { }
            }

            var req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
            req.UserAgent = "DesktopSnow/" + CurrentVersion;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (Stream inStream = resp.GetResponseStream())
            using (var outStream = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                long total = resp.ContentLength;
                byte[] buf = new byte[16384];
                long readTotal = 0;
                int lastPct = -1;
                int n;
                while ((n = inStream.Read(buf, 0, buf.Length)) > 0)
                {
                    outStream.Write(buf, 0, n);
                    readTotal += n;
                    if (total > 0 && onProgress != null)
                    {
                        int pct = (int)Math.Min(100, (readTotal * 100L) / total);
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            onProgress(pct);
                        }
                    }
                }
            }

            if (onProgress != null) onProgress(100);

            var fi = new FileInfo(tempExe);
            if (!fi.Exists || fi.Length < 16384)
                throw new InvalidDataException("Скачанный файл повреждён или слишком мал.");

            byte[] header = new byte[2];
            using (var fs = File.OpenRead(tempExe))
            {
                if (fs.Read(header, 0, 2) < 2 || header[0] != (byte)'M' || header[1] != (byte)'Z')
                    throw new InvalidDataException("Скачанный файл не является исполняемым файлом Windows (.exe).");
            }

            if (!string.IsNullOrEmpty(info.Sha256))
            {
                string actualHash = ComputeSha256(tempExe);
                if (!string.Equals(actualHash, info.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(tempExe); } catch { }
                    throw new InvalidDataException("Не совпала контрольная сумма SHA-256.");
                }
            }

            return tempExe;
        }

        public static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(filePath))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        public static void LaunchUpdateRelayAndExit(string tempNewExe, string targetExePath, int currentPid)
        {
            var psi = new ProcessStartInfo
            {
                FileName = tempNewExe,
                Arguments = string.Format(CultureInfo.InvariantCulture, "--apply-update {0} \"{1}\"", currentPid, targetExePath),
                UseShellExecute = false
            };
            Process.Start(psi);
        }

        public static int RunApplyUpdateMode(int oldPid, string targetExePath, bool relaunch = true)
        {
            try
            {
                if (oldPid > 0)
                {
                    try
                    {
                        using (Process oldProc = Process.GetProcessById(oldPid))
                        {
                            oldProc.WaitForExit(10000);
                        }
                    }
                    catch { }
                }

                string selfExe = Process.GetCurrentProcess().MainModule.FileName;
                string targetDir = Path.GetDirectoryName(targetExePath);
                if (!Directory.Exists(targetDir))
                    Directory.CreateDirectory(targetDir);

                Exception lastErr = null;
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    try
                    {
                        File.Copy(selfExe, targetExePath, true);
                        lastErr = null;
                        break;
                    }
                    catch (Exception ex)
                    {
                        lastErr = ex;
                        Thread.Sleep(150);
                    }
                }
                if (lastErr != null) throw lastErr;

                if (relaunch)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = targetExePath,
                        Arguments = string.Format(CultureInfo.InvariantCulture, "--background --cleanup-update \"{0}\"", selfExe),
                        UseShellExecute = false
                    });
                }
                return 0;
            }
            catch
            {
                return 1;
            }
        }

        public static void TryCleanupTempUpdate(string tempExePath)
        {
            if (string.IsNullOrEmpty(tempExePath)) return;
            string name = Path.GetFileName(tempExePath);
            if (!name.StartsWith("DesktopSnow_update_", StringComparison.OrdinalIgnoreCase)) return;

            for (int i = 0; i < 15; i++)
            {
                try
                {
                    if (File.Exists(tempExePath))
                        File.Delete(tempExePath);
                    break;
                }
                catch
                {
                    Thread.Sleep(150);
                }
            }
        }
    }
}
