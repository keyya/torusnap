using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace ToruSnap {
    internal static class AppUpdateTest {
        static void Check(bool condition, string message) {
            if (!condition) throw new Exception(message);
            Console.WriteLine("PASS: " + message);
        }
        static bool Invalid(Action action) {
            try { action(); return false; } catch (InvalidDataException) { return true; }
        }
        static int Main(string[] args) {
            try {
                var current = new Version(AppInfo.Version);
                var previous = new Version(0,9,0);
                string marker = "<!-- torusnap-updates-v1 -->";
                byte[] zip = File.ReadAllBytes(args[0]);
                string digest;
                using (var sha = SHA256.Create())
                    digest = "sha256:" + BitConverter.ToString(sha.ComputeHash(zip)).Replace("-","").ToLowerInvariant();
                string filename = Path.GetFileName(args[0]);
                string url = AppInfo.RepositoryUrl + "/releases/download/v" + current + "/" + filename;
                string json = String.Format("{{\"tag_name\":\"v{0}\",\"body\":\"{1}\\nRelease notes\",\"assets\":[{{\"name\":\"{2}\",\"browser_download_url\":\"{3}\",\"digest\":\"{4}\",\"size\":{5}}}]}}", current, marker, filename, url, digest, zip.Length);
                AppUpdate.Release release;
                using (var source = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    release = (AppUpdate.Release)new DataContractJsonSerializer(typeof(AppUpdate.Release)).ReadObject(source);
                Check(AppUpdate.Select(release,current)==null,"同じバージョンは更新しない");
                release.Prerelease=true;
                Check(AppUpdate.Select(release,previous)==null,"プレリリースは更新しない");
                release.Prerelease=false;
                release.Notes="以前の配布系列";
                Check(AppUpdate.Select(release,previous)==null,"旧配布系列は選択しない");
                release.Notes=marker+"\nRelease notes";
                var asset=release.Assets[0];
                asset.Url="https://example.com/"+filename;
                Check(Invalid(() => AppUpdate.Select(release,previous)),"公式リポジトリ外のZIPを拒否");
                asset.Url=url;
                var offer=AppUpdate.Select(release,previous);
                Check(offer.Version==current&&offer.Notes=="Release notes","正式リリースから更新と変更内容を取得");
                string destination=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"verified.exe");
                byte[] corrupt=(byte[])zip.Clone();
                corrupt[0]^=1;
                using (var input=new MemoryStream(corrupt))
                    Check(Invalid(() => AppUpdate.Extract(input,offer,destination))&&!File.Exists(destination),"破損ZIPから実行ファイルを取り出さない");
                using (var input=new MemoryStream(zip))AppUpdate.Extract(input,offer,destination);
                Check(File.Exists(destination),"配布ZIPのハッシュと実行ファイルの版を検証");
                if(Array.IndexOf(args,"--live")>=0) {
                    var live=AppUpdate.Check();
                    Check(live==null||live.Version>current,"公開GitHub APIへ接続して最新バージョンを確認");
                }
                return 0;
            } catch (Exception ex) { Console.WriteLine(ex); return 1; }
        }
    }
}
