using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DeskCategory
{
    public class UpdateReleaseInfo
    {
        public string Version { get; set; }
        public string TagName { get; set; }
        public string HtmlUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string PublishedAt { get; set; }
        public string MsiAssetName { get; set; }
        public string MsiDownloadUrl { get; set; }
        public long MsiSizeBytes { get; set; }
        public string ChecksumDownloadUrl { get; set; }
        public bool IsUpdateAvailable { get; set; }
        public bool NoReleasesYet { get; set; }
    }

    public static class UpdateService
    {
        private const string RepoPathPrefix = "/yangkunta/DeskCategory/";
        private const string ReleasesPageUrl = "https://github.com/yangkunta/DeskCategory/releases";
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/yangkunta/DeskCategory/releases/latest";
        private const int MaxApiJsonBytes = 2 * 1024 * 1024;
        private const int MaxChecksumBytes = 64 * 1024;
        private const long MaxMsiDownloadBytes = 100L * 1024 * 1024;
        private const int MaxRedirectHops = 5;
        private const int ApiTimeoutMs = 15000;
        private const int DownloadTimeoutMs = 300000;

        private static readonly string[] AllowedHosts = new string[]
        {
            "github.com",
            "api.github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com"
        };

        private static void EnsureTlsConfigured()
        {
            try
            {
                // 3072 = SecurityProtocolType.Tls12, 12288 = Tls13 (when supported on Windows 11 / .NET 4.8)
                SecurityProtocolType proto = (SecurityProtocolType)3072;
                try { proto |= (SecurityProtocolType)12288; } catch { }
                ServicePointManager.SecurityProtocol = proto;
            }
            catch { }
        }

        public static bool IsAllowedReleaseUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
            if (uri.Port != 443 && !uri.IsDefaultPort) return false;

            string host = uri.Host ?? string.Empty;
            for (int i = 0; i < AllowedHosts.Length; i++)
            {
                if (string.Equals(host, AllowedHosts[i], StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(host, "github.com", StringComparison.OrdinalIgnoreCase))
                    {
                        return uri.AbsolutePath.StartsWith(RepoPathPrefix, StringComparison.OrdinalIgnoreCase);
                    }
                    return true;
                }
            }
            return false;
        }

        public static bool IsAllowedRepoGitHubUrl(string url)
        {
            if (!IsAllowedReleaseUrl(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri)) return false;
            return string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) &&
                   uri.AbsolutePath.StartsWith(RepoPathPrefix, StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryParseSemVer(string raw, out int major, out int minor, out int patch, out bool isPrerelease)
        {
            major = 0;
            minor = 0;
            patch = 0;
            isPrerelease = false;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(1).Trim();
            }

            int plusIdx = s.IndexOf('+');
            if (plusIdx >= 0) s = s.Substring(0, plusIdx);

            int dashIdx = s.IndexOf('-');
            if (dashIdx >= 0)
            {
                isPrerelease = true;
                s = s.Substring(0, dashIdx);
            }

            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 3) return false;
            if (!int.TryParse(parts[0], out major) || major < 0) return false;
            if (!int.TryParse(parts[1], out minor) || minor < 0) return false;
            if (parts.Length >= 3)
            {
                if (!int.TryParse(parts[2], out patch) || patch < 0) return false;
            }
            return true;
        }

        public static int CompareVersions(string a, string b)
        {
            int aMaj, aMin, aPat, bMaj, bMin, bPat;
            bool aPre, bPre;
            bool okA = TryParseSemVer(a, out aMaj, out aMin, out aPat, out aPre);
            bool okB = TryParseSemVer(b, out bMaj, out bMin, out bPat, out bPre);
            if (!okA && !okB) return 0;
            if (!okA) return -1;
            if (!okB) return 1;

            if (aMaj != bMaj) return aMaj.CompareTo(bMaj);
            if (aMin != bMin) return aMin.CompareTo(bMin);
            if (aPat != bPat) return aPat.CompareTo(bPat);
            if (aPre == bPre) return 0;
            return aPre ? -1 : 1;
        }

        public static bool TryFindChecksumForFile(string checksumText, string fileName, out string expectedSha256)
        {
            expectedSha256 = string.Empty;
            if (string.IsNullOrWhiteSpace(checksumText) || string.IsNullOrWhiteSpace(fileName)) return false;

            string[] lines = checksumText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length < 66) continue;

                string hashPart = line.Substring(0, 64);
                if (!IsHex64(hashPart)) continue;

                string rest = line.Substring(64).TrimStart();
                if (rest.StartsWith("*", StringComparison.Ordinal))
                {
                    rest = rest.Substring(1).TrimStart();
                }

                string entryName = Path.GetFileName(rest.Trim());
                if (string.Equals(entryName, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    expectedSha256 = hashPart.ToLowerInvariant();
                    return true;
                }
            }
            return false;
        }

        private static bool IsHex64(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 64) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool isHex = (c >= '0' && c <= '9') ||
                             (c >= 'a' && c <= 'f') ||
                             (c >= 'A' && c <= 'F');
                if (!isHex) return false;
            }
            return true;
        }

        public static string GetUpdatesDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DeskCategory",
                "Updates");
        }

        public static async Task<UpdateReleaseInfo> CheckForUpdateAsync(CancellationToken ct)
        {
            EnsureTlsConfigured();
            ct.ThrowIfCancellationRequested();

            using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeoutCts.CancelAfter(ApiTimeoutMs);
                CancellationToken effCt = timeoutCts.Token;

                var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                req.Method = "GET";
                req.Accept = "application/vnd.github+json";
                req.UserAgent = "DeskCategory/" + BuildInfo.Version;
                req.Timeout = ApiTimeoutMs;
                req.ReadWriteTimeout = ApiTimeoutMs;
                req.AllowAutoRedirect = false;

                HttpWebResponse response = null;
                using (effCt.Register(() => { try { req.Abort(); } catch { } }))
                {
                    try
                    {
                        response = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false);
                        using (response)
                        using (Stream stream = response.GetResponseStream())
                        {
                            string json = ReadTextWithLimit(stream, MaxApiJsonBytes, effCt);
                            return ParseLatestReleaseJson(json);
                        }
                    }
                    catch (WebException wex)
                    {
                        var errResp = wex.Response as HttpWebResponse;
                        if (errResp != null)
                        {
                            HttpStatusCode status = errResp.StatusCode;
                            try { errResp.Close(); } catch { }
                            if (status == HttpStatusCode.NotFound && !effCt.IsCancellationRequested)
                            {
                                return new UpdateReleaseInfo
                                {
                                    Version = BuildInfo.Version,
                                    NoReleasesYet = true,
                                    IsUpdateAvailable = false
                                };
                            }
                        }
                        if (effCt.IsCancellationRequested)
                        {
                            throw new OperationCanceledException(effCt);
                        }
                        throw;
                    }
                }
            }
        }

        private static string ReadTextWithLimit(Stream stream, int maxBytes, CancellationToken ct)
        {
            if (stream == null) return string.Empty;
            using (var ms = new MemoryStream())
            {
                byte[] buf = new byte[8192];
                int total = 0;
                int read;
                while ((read = stream.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    total += read;
                    if (total > maxBytes)
                    {
                        throw new InvalidDataException("Response size exceeded safety limit.");
                    }
                    ms.Write(buf, 0, read);
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static UpdateReleaseInfo ParseLatestReleaseJson(string json)
        {
            var ser = new JavaScriptSerializer();
            ser.MaxJsonLength = MaxApiJsonBytes;
            ser.RecursionLimit = 16;

            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null)
            {
                throw new InvalidDataException("Invalid release JSON.");
            }

            string tag = GetStringField(root, "tag_name");
            string htmlUrl = GetStringField(root, "html_url");
            string body = GetStringField(root, "body");
            string publishedAt = GetStringField(root, "published_at");

            string normalizedVer = tag.Trim();
            if (normalizedVer.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                normalizedVer = normalizedVer.Substring(1).Trim();
            }

            var info = new UpdateReleaseInfo
            {
                TagName = tag,
                Version = string.IsNullOrEmpty(normalizedVer) ? BuildInfo.Version : normalizedVer,
                HtmlUrl = IsAllowedRepoGitHubUrl(htmlUrl) ? htmlUrl.Trim() : ReleasesPageUrl,
                ReleaseNotes = body ?? string.Empty,
                PublishedAt = publishedAt ?? string.Empty,
                IsUpdateAvailable = CompareVersions(normalizedVer, BuildInfo.Version) > 0,
                NoReleasesYet = false
            };

            object assetsObj;
            if (root.TryGetValue("assets", out assetsObj))
            {
                var assets = assetsObj as System.Collections.IEnumerable;
                if (assets != null)
                {
                    foreach (object item in assets)
                    {
                        var asset = item as Dictionary<string, object>;
                        if (asset == null) continue;

                        string name = GetStringField(asset, "name");
                        string dlUrl = GetStringField(asset, "browser_download_url");
                        if (!IsAllowedReleaseUrl(dlUrl)) continue;

                        if (name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(info.MsiDownloadUrl))
                        {
                            info.MsiAssetName = name;
                            info.MsiDownloadUrl = dlUrl.Trim();
                            object szObj;
                            if (asset.TryGetValue("size", out szObj) && szObj != null)
                            {
                                try { info.MsiSizeBytes = Convert.ToInt64(szObj); } catch { }
                            }
                        }
                        else if (string.Equals(name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                        {
                            info.ChecksumDownloadUrl = dlUrl.Trim();
                        }
                    }
                }
            }

            return info;
        }

        private static string GetStringField(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null)
            {
                return val.ToString();
            }
            return string.Empty;
        }

        public static async Task<string> DownloadAndVerifyMsiAsync(
            UpdateReleaseInfo info,
            Action<int> onProgressPercent,
            Action<string> onStatusText,
            CancellationToken ct)
        {
            if (info == null || !IsAllowedReleaseUrl(info.MsiDownloadUrl) || string.IsNullOrWhiteSpace(info.MsiAssetName))
            {
                throw new InvalidOperationException(Loc.T("update.no_msi_hint"));
            }
            if (!IsAllowedReleaseUrl(info.ChecksumDownloadUrl))
            {
                throw new InvalidDataException(Loc.T("update.missing_checksum"));
            }

            EnsureTlsConfigured();

            if (onStatusText != null) onStatusText(Loc.T("update.verifying"));
            string checksumText = await DownloadTextWithValidatedRedirectsAsync(info.ChecksumDownloadUrl, MaxChecksumBytes, ct).ConfigureAwait(false);
            string expectedHash;
            if (!TryFindChecksumForFile(checksumText, info.MsiAssetName, out expectedHash))
            {
                throw new InvalidDataException(Loc.T("update.missing_checksum"));
            }

            string updatesDir = GetUpdatesDirectory();
            if (!Directory.Exists(updatesDir)) Directory.CreateDirectory(updatesDir);

            string safeVer = SanitizeFileToken(info.Version);
            string finalPath = Path.Combine(updatesDir, string.Format("DeskCategory-{0}-x64.msi", safeVer));
            string partPath = finalPath + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".part";

            try
            {
                await DownloadFileWithValidatedRedirectsAsync(
                    info.MsiDownloadUrl,
                    partPath,
                    info.MsiSizeBytes,
                    onProgressPercent,
                    onStatusText,
                    ct).ConfigureAwait(false);

                ct.ThrowIfCancellationRequested();
                if (onStatusText != null) onStatusText(Loc.T("update.verifying"));

                string actualHash = ComputeSha256Hex(partPath);
                ct.ThrowIfCancellationRequested();

                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(Loc.T("update.hash_mismatch"));
                }

                VerifyDownloadedMsiAuthenticode(Win32Interop.GetCurrentExecutablePath(), partPath);

                if (File.Exists(finalPath))
                {
                    File.Delete(finalPath);
                }
                File.Move(partPath, finalPath);
                return finalPath;
            }
            catch
            {
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                throw;
            }
        }

        private static string SanitizeFileToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "latest";
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '.' || c == '-' || c == '_')
                {
                    sb.Append(c);
                }
            }
            return sb.Length > 0 ? sb.ToString() : "latest";
        }

        private static async Task<T> WithValidatedResponseAsync<T>(
            string url,
            int timeoutMs,
            CancellationToken ct,
            Func<HttpWebResponse, CancellationToken, Task<T>> handleResponse)
        {
            using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeoutCts.CancelAfter(timeoutMs);
                CancellationToken effCt = timeoutCts.Token;

                string currentUrl = url;
                for (int hop = 0; hop <= MaxRedirectHops; hop++)
                {
                    effCt.ThrowIfCancellationRequested();
                    if (!IsAllowedReleaseUrl(currentUrl))
                    {
                        throw new UnauthorizedAccessException("Blocked redirect to untrusted host.");
                    }

                    var req = (HttpWebRequest)WebRequest.Create(currentUrl);
                    req.Method = "GET";
                    req.UserAgent = "DeskCategory/" + BuildInfo.Version;
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;
                    req.AllowAutoRedirect = false;

                    using (effCt.Register(() => { try { req.Abort(); } catch { } }))
                    {
                        HttpWebResponse resp = null;
                        try
                        {
                            resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false);
                        }
                        catch (WebException wex)
                        {
                            if (wex.Response != null)
                            {
                                try { wex.Response.Close(); } catch { }
                            }
                            if (effCt.IsCancellationRequested)
                            {
                                throw new OperationCanceledException(effCt);
                            }
                            throw;
                        }

                        int code = (int)resp.StatusCode;
                        if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                        {
                            string loc = resp.Headers["Location"];
                            resp.Close();
                            if (string.IsNullOrWhiteSpace(loc))
                            {
                                throw new WebException("Empty redirect location.");
                            }
                            Uri baseUri = new Uri(currentUrl);
                            Uri nextUri = new Uri(baseUri, loc);
                            currentUrl = nextUri.AbsoluteUri;
                            continue;
                        }
                        if (code < 200 || code >= 300)
                        {
                            resp.Close();
                            throw new WebException("HTTP error " + code);
                        }

                        using (resp)
                        {
                            try
                            {
                                return await handleResponse(resp, effCt).ConfigureAwait(false);
                            }
                            catch (Exception)
                            {
                                if (effCt.IsCancellationRequested)
                                {
                                    throw new OperationCanceledException(effCt);
                                }
                                throw;
                            }
                        }
                    }
                }
                throw new WebException("Too many redirects.");
            }
        }

        private static Task<string> DownloadTextWithValidatedRedirectsAsync(string url, int maxBytes, CancellationToken ct)
        {
            return WithValidatedResponseAsync(url, ApiTimeoutMs, ct, (resp, effCt) =>
            {
                using (Stream s = resp.GetResponseStream())
                {
                    return Task.FromResult(ReadTextWithLimit(s, maxBytes, effCt));
                }
            });
        }

        private static Task<bool> DownloadFileWithValidatedRedirectsAsync(
            string url,
            string destPath,
            long expectedSize,
            Action<int> onProgressPercent,
            Action<string> onStatusText,
            CancellationToken ct)
        {
            return WithValidatedResponseAsync(url, DownloadTimeoutMs, ct, async (resp, effCt) =>
            {
                using (Stream src = resp.GetResponseStream())
                using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    long totalBytes = resp.ContentLength > 0 ? resp.ContentLength : expectedSize;
                    if (totalBytes > MaxMsiDownloadBytes)
                    {
                        throw new InvalidDataException("Installer exceeds maximum allowed size.");
                    }

                    byte[] buffer = new byte[65536];
                    long received = 0;
                    int lastPct = -1;
                    int read;
                    while ((read = await src.ReadAsync(buffer, 0, buffer.Length, effCt).ConfigureAwait(false)) > 0)
                    {
                        effCt.ThrowIfCancellationRequested();
                        received += read;
                        if (received > MaxMsiDownloadBytes)
                        {
                            throw new InvalidDataException("Installer exceeded maximum allowed download size.");
                        }
                        await fs.WriteAsync(buffer, 0, read, effCt).ConfigureAwait(false);

                        if (totalBytes > 0)
                        {
                            int pct = (int)Math.Max(0, Math.Min(100, (received * 100L) / totalBytes));
                            if (pct != lastPct)
                            {
                                lastPct = pct;
                                if (onProgressPercent != null) onProgressPercent(pct);
                                if (onStatusText != null) onStatusText(Loc.Tf("update.downloading", pct));
                            }
                        }
                    }
                }
                return true;
            });
        }

        private static string ComputeSha256Hex(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(filePath))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static void VerifyDownloadedMsiAuthenticode(string currentExePath, string downloadedMsiPath)
        {
            AuthenticodeStatus msiStatus = Win32Interop.VerifyAuthenticodeSignature(downloadedMsiPath);
            if (msiStatus == AuthenticodeStatus.InvalidOrUntrusted)
            {
                throw new InvalidDataException(Loc.T("update.signature_invalid"));
            }

            if (!string.IsNullOrWhiteSpace(currentExePath) &&
                File.Exists(currentExePath) &&
                Win32Interop.VerifyAuthenticodeSignature(currentExePath) == AuthenticodeStatus.Valid)
            {
                if (msiStatus != AuthenticodeStatus.Valid)
                {
                    throw new InvalidDataException(Loc.T("update.signature_invalid"));
                }

                string currentSubject = Win32Interop.GetAuthenticodeSignerSubject(currentExePath);
                string msiSubject = Win32Interop.GetAuthenticodeSignerSubject(downloadedMsiPath);
                if (string.IsNullOrWhiteSpace(currentSubject) ||
                    string.IsNullOrWhiteSpace(msiSubject) ||
                    !string.Equals(currentSubject.Trim(), msiSubject.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(Loc.T("update.signature_invalid"));
                }
            }
        }

        public static void LaunchVerifiedInstaller(string verifiedMsiPath)
        {
            if (string.IsNullOrWhiteSpace(verifiedMsiPath) || !File.Exists(verifiedMsiPath))
            {
                throw new FileNotFoundException("Installer not found.", verifiedMsiPath);
            }

            string fullMsi = Path.GetFullPath(verifiedMsiPath);
            string updatesRoot = Path.GetFullPath(GetUpdatesDirectory())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!fullMsi.StartsWith(updatesRoot, StringComparison.OrdinalIgnoreCase) ||
                !fullMsi.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("Refused to launch installer outside Updates directory.");
            }

            VerifyDownloadedMsiAuthenticode(Win32Interop.GetCurrentExecutablePath(), fullMsi);

            string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string msiexecPath = Path.Combine(systemDir, "msiexec.exe");
            var psi = new ProcessStartInfo
            {
                FileName = msiexecPath,
                Arguments = "/i \"" + fullMsi + "\"",
                WorkingDirectory = Path.GetDirectoryName(fullMsi),
                UseShellExecute = false
            };
            using (Process p = Process.Start(psi)) { }
        }

        public static void OpenReleasePageSafe(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            string trimmed = url.Trim();
            if (!IsAllowedRepoGitHubUrl(trimmed)) return;
            Uri uri;
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out uri)) return;

            var psi = new ProcessStartInfo
            {
                FileName = uri.AbsoluteUri,
                UseShellExecute = true
            };
            using (Process p = Process.Start(psi)) { }
        }
    }
}
