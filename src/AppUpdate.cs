using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class AppUpdate {
        const string Marker = "<!-- torusnap-updates-v1 -->";
        const string ReleaseApi = "https://api.github.com/repos/keyya/torusnap/releases/latest";
        const long MaxBytes = 32 * 1024 * 1024;

        [DataContract] internal sealed class Release {
            [DataMember(Name="tag_name")] internal string Tag { get; set; }
            [DataMember(Name="body")] internal string Notes { get; set; }
            [DataMember(Name="draft")] internal bool Draft { get; set; }
            [DataMember(Name="prerelease")] internal bool Prerelease { get; set; }
            [DataMember(Name="assets")] internal Asset[] Assets { get; set; }
        }
        [DataContract] internal sealed class Asset {
            [DataMember(Name="name")] internal string Name { get; set; }
            [DataMember(Name="browser_download_url")] internal string Url { get; set; }
            [DataMember(Name="digest")] internal string Digest { get; set; }
            [DataMember(Name="size")] internal long Size { get; set; }
        }
        internal sealed class Offer {
            internal Version Version;
            internal string Notes;
            internal Asset File;
        }

        internal static Offer Select(Release release, Version installed) {
            Version version;
            if (release == null || release.Draft || release.Prerelease ||
                !Regex.IsMatch(release.Tag ?? "", @"\Av\d+\.\d+\.\d+\z") ||
                !Version.TryParse(release.Tag.Substring(1), out version) || version <= installed)
                return null;
            // Exclude releases from the numbering used before the public 1.0.0 launch.
            if (!(release.Notes ?? "").Contains(Marker)) return null;
            string name = "ToruSnap-v" + version + "-win-x64.zip";
            string url = AppInfo.RepositoryUrl + "/releases/download/" + release.Tag + "/" + name;
            var asset = Array.Find(release.Assets ?? new Asset[0], a => a != null && a.Name == name && a.Url == url);
            if (asset == null || asset.Size <= 0 || asset.Size > MaxBytes ||
                !Regex.IsMatch(asset.Digest ?? "", @"\Asha256:[0-9a-fA-F]{64}\z"))
                throw new InvalidDataException(L.T("更新用ZIPまたはSHA-256を確認できません。"));
            return new Offer { Version=version, Notes=release.Notes.Replace(Marker,"").Trim(), File=asset };
        }

        static HttpWebResponse Get(string url) {
            // The Framework compiler targets older defaults; GitHub requires TLS 1.2 or later.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "ToruSnap/" + AppInfo.Version;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            return (HttpWebResponse)request.GetResponse();
        }

        internal static Offer Check() {
            try {
                using (var response = Get(ReleaseApi))
                using (var input = response.GetResponseStream())
                    return Select((Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(input), new Version(AppInfo.Version));
            } catch (WebException ex) {
                using (var response = ex.Response as HttpWebResponse) {
                    if (response != null && response.StatusCode == HttpStatusCode.NotFound)
                        throw new InvalidOperationException(L.T("公開リリースにアクセスできません。"));
                }
                throw;
            }
        }

        static void CopyLimited(Stream input, Stream output, long length) {
            byte[] buffer = new byte[81920];
            long written = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) != 0) {
                written += read;
                if (written > length) throw new InvalidDataException(L.T("更新ファイルのサイズが一致しません。"));
                output.Write(buffer, 0, read);
            }
            if (written != length) throw new InvalidDataException(L.T("更新ファイルのサイズが一致しません。"));
        }

        internal static void Extract(Stream zip, Offer update, string destination) {
            using (var sha = SHA256.Create()) {
                string actual = "sha256:" + BitConverter.ToString(sha.ComputeHash(zip)).Replace("-", "");
                if (!String.Equals(actual, update.File.Digest, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(L.T("更新用ZIPのSHA-256が一致しません。"));
            }
            zip.Position = 0;
            using (var archive = new ZipArchive(zip, ZipArchiveMode.Read, true)) {
                ZipArchiveEntry exe = null;
                foreach (var entry in archive.Entries) {
                    if (entry.FullName != "ToruSnap.exe") continue;
                    if (exe != null) throw new InvalidDataException(L.T("更新用ZIPに有効なToruSnap.exeがありません。"));
                    exe = entry;
                }
                if (exe == null || exe.Length <= 0 || exe.Length > MaxBytes)
                    throw new InvalidDataException(L.T("更新用ZIPに有効なToruSnap.exeがありません。"));
                using (var input = exe.Open())
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write))
                    CopyLimited(input, output, exe.Length);
            }
            var info = FileVersionInfo.GetVersionInfo(destination);
            if (info.ProductName != "ToruSnap" || info.ProductVersion != update.Version.ToString())
                throw new InvalidDataException(L.T("更新ファイルのバージョンが一致しません。"));
        }

        internal static string Prepare(Offer update, string target) {
            string folder = Path.Combine(Path.GetDirectoryName(target), ".torusnap-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try {
                using (var zip = new MemoryStream()) {
                    using (var response = Get(update.File.Url))
                    using (var input = response.GetResponseStream())
                        CopyLimited(input, zip, update.File.Size);
                    zip.Position = 0;
                    Extract(zip, update, Path.Combine(folder, "next.exe"));
                }
                string helper = Path.Combine(folder, "apply.exe");
                File.Copy(target, helper);
                return helper;
            } catch {
                CleanPreparation(folder);
                throw;
            }
        }

        internal static void CleanPreparation(string folder) {
            try {
                File.Delete(Path.Combine(folder, "next.exe"));
                File.Delete(Path.Combine(folder, "apply.exe"));
                Directory.Delete(folder);
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }

        internal static void StartHelper(string helper, string target) {
            using (var current = Process.GetCurrentProcess())
            using (Process.Start(new ProcessStartInfo(helper, "--apply-update " + current.Id + " \"" + target + "\" " + (L.Language ?? "ja")) { UseShellExecute=false })) {}
        }

        // The helper is a copy of the running app. It waits for the original process
        // (including its single-instance mutex) to exit before replacing the executable.
        internal static void Apply(string[] args) {
            if (args.Length != 4) return;
            L.SetLanguage(args[3]);
            string folder = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            if (!Regex.IsMatch(Path.GetFileName(folder), @"\A\.torusnap-update-[0-9a-f]{32}\z")) return;
            string target = Path.GetFullPath(args[2]);
            if (!String.Equals(Path.GetDirectoryName(target), Path.GetDirectoryName(folder), StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase)) return;
            try {
                int pid;
                if (!Int32.TryParse(args[1], out pid)) return;
                Process parent = null;
                try { parent = Process.GetProcessById(pid); } catch (ArgumentException) {}
                using (parent) {
                    if (parent != null && !parent.WaitForExit(30000))
                        throw new IOException(L.T("ToruSnapの終了を待てなかったため、更新を中止しました。"));
                }
                string backup = Path.Combine(folder, "previous.exe");
                File.Replace(Path.Combine(folder, "next.exe"), target, backup);
                try { Restart(target); }
                catch {
                    File.Replace(backup, target, null);
                    throw;
                }
            } catch (Exception ex) {
                MessageBox.Show(L.T("更新できませんでした。") + "\n" + ex.Message, "ToruSnap");
            }
        }

        static void Restart(string target) {
            using (Process.Start(new ProcessStartInfo(target) {UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(target)})) {}
        }
    }
}
