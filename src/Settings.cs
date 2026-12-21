using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace ToruSnap {
    [DataContract] internal sealed class Settings {
        [DataMember] public string Folder;
        [DataMember] public string Format = "PNG";
        [DataMember] public int ImageQuality = 100;
        [DataMember] public bool Copy = true;
        [DataMember] public bool AutoSave = true;
        [DataMember] public bool ShowPreview = true;
        [DataMember] public bool IncludeCursor;
        [DataMember] public string Language = "ja";
        [DataMember] public int HistoryLimit = CaptureHistory.DefaultLimit;
        [DataMember] public bool Tray = true;
        [DataMember] public bool DarkMode;
        [DataMember] public bool StartWithWindows;
        [DataMember] public int Delay;
        [DataMember] public bool Hotkeys = true;
        [DataMember] public HotkeyBinding RegionHotkey=HotkeyBinding.Default(0);
        [DataMember] public HotkeyBinding FullscreenHotkey=HotkeyBinding.Default(1);
        [DataMember] public HotkeyBinding WindowHotkey=HotkeyBinding.Default(2);
        [DataMember] public HotkeyBinding RepeatRegionHotkey=HotkeyBinding.Default(3);
        [DataMember] public Rectangle LastRegion;
        [DataMember] public string FilenamePrefix = "Screenshot";
        [DataMember] public bool FilenameDate = true;
        [DataMember] public bool FilenameTime = true;
        [DataMember] public string FilenameStyle = "Milliseconds";
        [DataMember] public string FilenameDateTimeFormat;
        [OnDeserializing] void SetFilenameDefaults(StreamingContext context) {
            FilenamePrefix="Screenshot";FilenameDate=true;FilenameTime=true;FilenameStyle="Milliseconds";ImageQuality=100;ShowPreview=true;Language="ja";HistoryLimit=CaptureHistory.DefaultLimit;
            RegionHotkey=HotkeyBinding.Default(0);FullscreenHotkey=HotkeyBinding.Default(1);WindowHotkey=HotkeyBinding.Default(2);RepeatRegionHotkey=HotkeyBinding.Default(3);
        }
        internal static bool Portable { get { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable.txt")); } }
        internal static string FilePath { get { return Path.Combine(Portable ? AppDomain.CurrentDomain.BaseDirectory : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ToruSnap"), "settings.json"); } }
        internal static Settings LoadCurrent() {
            string legacy=Portable?null:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Screenlet","settings.json");
            return LoadWithFallback(FilePath,legacy);
        }
        internal static Settings LoadWithFallback(string path,string legacy) {
            return Load(!File.Exists(path)&&legacy!=null&&File.Exists(legacy)?legacy:path);
        }
        internal static Settings Defaults() { return new Settings { Folder = Portable ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Screenshots") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ToruSnap") }; }
        internal void Normalize() {
            if(Language!="en"&&Language!="ja")Language="ja";
            HistoryLimit=Math.Max(CaptureHistory.MinimumLimit,Math.Min(CaptureHistory.MaximumLimit,HistoryLimit));
            if (String.IsNullOrWhiteSpace(Folder)) Folder = Defaults().Folder;
            if (Format != "PNG" && Format != "JPEG" && Format != "WebP") Format = "PNG";
            ImageQuality=Math.Max(1,Math.Min(100,ImageQuality));
            Delay = Math.Max(0, Math.Min(10, Delay));
            if(RegionHotkey==null)RegionHotkey=HotkeyBinding.Default(0);if(FullscreenHotkey==null)FullscreenHotkey=HotkeyBinding.Default(1);if(WindowHotkey==null)WindowHotkey=HotkeyBinding.Default(2);
            if(RepeatRegionHotkey==null)RepeatRegionHotkey=HotkeyBinding.Default(3);
            var hotkeys=GetHotkeys();for(int i=0;i<hotkeys.Length;i++)hotkeys[i].Normalize(i);
            if(FilenamePrefix==null)FilenamePrefix="Screenshot";
            foreach(char invalid in Path.GetInvalidFileNameChars())FilenamePrefix=FilenamePrefix.Replace(invalid,'_');
            FilenamePrefix=FilenamePrefix.Trim().TrimEnd('.');if(FilenamePrefix.Length>80)FilenamePrefix=FilenamePrefix.Substring(0,80);
            if(FilenameStyle!="Standard"&&FilenameStyle!="Compact"&&FilenameStyle!="Japanese"&&FilenameStyle!="Milliseconds")FilenameStyle="Milliseconds";
            if(FilenameDateTimeFormat==null)FilenameDateTimeFormat=GetTimestampFormat();
            if((FilenameDate||FilenameTime)&&Capture.TimestampFormatError(FilenameDateTimeFormat)!=null)FilenameDateTimeFormat="yyyy-MM-dd_HH-mm-ss-fff";
        }
        internal HotkeyBinding[] GetHotkeys() {return new[]{RegionHotkey,FullscreenHotkey,WindowHotkey,RepeatRegionHotkey};}
        internal string GetTimestampFormat() {
            if(FilenameDateTimeFormat!=null)return FilenameDateTimeFormat;
            string date="yyyy-MM-dd",time="HH-mm-ss";
            if(FilenameStyle=="Compact") {date="yyyyMMdd";time="HHmmss";}
            if(FilenameStyle=="Japanese") {date="yyyy年MM月dd日";time="HH時mm分ss秒";}
            if(FilenameStyle=="Milliseconds")time="HH-mm-ss-fff";
            return FilenameDate&&FilenameTime?date+"_"+time:FilenameDate?date:FilenameTime?time:"";
        }
        internal static Settings Load(string path) {
            if (!File.Exists(path)) return Defaults();
            using (var stream = File.OpenRead(path)) { var settings = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(stream); settings.Normalize(); return settings; }
        }
        internal void Save(string path) {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path)); Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try {
                using (var stream = File.Create(temp)) new DataContractJsonSerializer(typeof(Settings)).WriteObject(stream, this);
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
    internal static class Capture {
        internal static string TimestampFormatError(string format) {
            try {FormatTimestamp(format,new DateTime(2026,12,10,13,24,35,678));return null;}
            catch(ArgumentException ex) {return ex.Message;}
        }
        static string FormatTimestamp(string format,DateTime timestamp) {
            if(String.IsNullOrWhiteSpace(format))throw new ArgumentException(L.T("日時の書式を入力してください。例：yyyyMMdd_HHmmss"));
            if(format.Length>100)throw new ArgumentException(L.T("日時の書式は100文字以内で入力してください。"));
            string result;
            try {result=timestamp.ToString(format,CultureInfo.InvariantCulture);}
            catch(FormatException) {throw new ArgumentException(L.T("日時の書式が正しくありません。引用符や %、\\ の使い方を確認してください。"));}
            if(String.IsNullOrWhiteSpace(result))throw new ArgumentException(L.T("日時が空になる書式は使えません。"));
            if(result.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new ArgumentException(L.T("日時の区切りには / や : の代わりに - や _ を使ってください。"));
            if(result.Length>140)throw new ArgumentException(L.T("日時の出力結果は140文字以内にしてください。"));
            return result;
        }
        internal static string PrefixError(string prefix) {
            if(prefix.Length>80)return L.T("プレフィックスは80文字以内で入力してください。");
            if(prefix.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return L.T("プレフィックスに \\ / : * ? \" < > | や改行は使えません。");
            return null;
        }
        internal static string FileName(Settings settings,DateTime timestamp) {
            string prefix=(settings.FilenamePrefix??"Screenshot").Trim().TrimEnd('.');
            string error=PrefixError(prefix);if(error!=null)throw new ArgumentException(error);
            var parts=new System.Collections.Generic.List<string>();if(prefix.Length>0)parts.Add(prefix);
            if(settings.FilenameDate||settings.FilenameTime)parts.Add(FormatTimestamp(settings.GetTimestampFormat(),timestamp));
            string stem=parts.Count==0?"Screenshot":String.Join("_",parts.ToArray());
            string device=stem.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            if(device=="CON"||device=="PRN"||device=="AUX"||device=="NUL"||System.Text.RegularExpressions.Regex.IsMatch(device,@"^(COM|LPT)[1-9¹²³]$"))stem="_"+stem;
            return stem+ImageWriter.Extension(settings.Format);
        }
        internal static Rectangle Between(Point start, Point end) { return Rectangle.FromLTRB(Math.Min(start.X,end.X), Math.Min(start.Y,end.Y), Math.Max(start.X,end.X), Math.Max(start.Y,end.Y)); }
        internal static bool ValidRegion(Rectangle region,Rectangle bounds) {
            return region.Width>=2&&region.Height>=2&&region.Left>=bounds.Left&&region.Top>=bounds.Top&&
                (long)region.X+region.Width<=(long)bounds.X+bounds.Width&&(long)region.Y+region.Height<=(long)bounds.Y+bounds.Height;
        }
        internal static Bitmap Desktop(Rectangle bounds,bool includeCursor=false) {
            var bitmap = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try {
                using(var cursor=includeCursor?CursorSnapshot.Capture():null) {
                    using(var g=Graphics.FromImage(bitmap))g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size,CopyPixelOperation.SourceCopy);
                    if(cursor!=null)cursor.Draw(bitmap,bounds.Location);
                }
                return bitmap;
            }
            catch { bitmap.Dispose(); throw; }
        }
        internal static string Save(Bitmap bitmap, Settings settings) {
            return Save(bitmap,settings,DateTime.Now);
        }
        internal static string Save(Bitmap bitmap, Settings settings,DateTime timestamp) {
            Directory.CreateDirectory(settings.Folder);
            string filename=FileName(settings,timestamp),ext=Path.GetExtension(filename),stem=Path.GetFileNameWithoutExtension(filename);
            using(var encoded=new MemoryStream()) {
            ImageWriter.Write(bitmap,encoded,settings.Format,settings.ImageQuality);
            for (int i = 0; ; i++) {
                string path = Path.Combine(settings.Folder, stem + (i == 0 ? "" : "_" + i) + ext);
                FileStream stream;
                try { stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write); }
                catch (IOException) { if (File.Exists(path)) continue; throw; }
                using (stream) {encoded.Position=0;encoded.CopyTo(stream);}
                return path;
            }
            }
        }
    }
}
