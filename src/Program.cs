using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class Program {
        [STAThread] static void Main(string[] args) {
            if(args.Length>0&&args[0]=="--apply-update") {AppUpdate.Apply(args);return;}
            if(args.Length>0&&args[0]=="--self-test") {SelfTest.Run(args.Length>1?args[1]:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-output"));return;}
            Settings settings;string loadError=null;
            try {settings=Settings.LoadCurrent();}catch(Exception ex) {settings=Settings.Defaults();loadError=ex.Message;}
            L.SetLanguage(settings.Language);
            bool created;
            // The original mutex still prevents simultaneous use of the old and renamed builds.
            using(var mutex=new Mutex(true,"Local\\Screenlet.Desktop.v1",out created)) {
                if(!created) {MessageBox.Show(L.T("ToruSnap はすでに起動しています。タスクトレイから開いてください。"),"ToruSnap");return;}
                ThirdPartyNotices.RefreshLegacyCopy(AppDomain.CurrentDomain.BaseDirectory);
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                if(loadError!=null)MessageBox.Show(L.T("設定を読み込めなかったため、初期設定で起動します。\n")+loadError,"ToruSnap");
                if(settings.StartWithWindows) {
                    try {StartupManager.MigrateRegistration();}
                    catch(Exception ex) {MessageBox.Show(L.T("設定を保存できませんでした。\n")+ex.Message,"ToruSnap");}
                }
                Theme.SetDark(settings.DarkMode);
                Application.Run(new MainForm(settings,Array.IndexOf(args,"--tray")>=0));
            }
        }
    }
    internal static class SelfTest {
        internal static void Run(string output) {
            Directory.CreateDirectory(output);var log=new System.Collections.Generic.List<string>();
            try {
                Check(Capture.Between(new Point(20,30),new Point(-10,-15))==new Rectangle(-10,-15,30,45),"逆方向・負座標の範囲選択",log);
                TestAppearanceAndStartup(output,log);
                TestCapturePreferences(output,log);
                var shortcuts=Settings.Defaults();
                Check(shortcuts.RegionHotkey.DisplayName=="Ctrl+Shift+1"&&shortcuts.FullscreenHotkey.DisplayName=="Ctrl+Shift+2"&&shortcuts.WindowHotkey.DisplayName=="Ctrl+Shift+3","撮影ごとの初期ショートカット",log);
                shortcuts.RegionHotkey=new HotkeyBinding {Key=(int)Keys.F9,Modifiers=15};
                Check(shortcuts.RegionHotkey.DisplayName=="Ctrl+Alt+Shift+Win+F9"&&shortcuts.RegionHotkey.RegistrationModifiers==0x400f,"4つの修飾キーを組み合わせて表示・登録",log);
                bool modifierRoundtrip=true;string shortcutConfig=Path.Combine(output,"hotkeys.json");
                for(int mask=0;mask<16;mask++) {
                    shortcuts.RegionHotkey.Modifiers=mask;shortcuts.WindowHotkey.Enabled=false;shortcuts.Save(shortcutConfig);var read=Settings.Load(shortcutConfig);
                    modifierRoundtrip&=read.RegionHotkey.Modifiers==mask&&read.RegionHotkey.Key==(int)Keys.F9&&!read.WindowHotkey.Enabled;
                }
                Check(modifierRoundtrip,"修飾キーなし〜4つすべての16通りを保存・再読込",log);
                shortcuts.RegionHotkey=new HotkeyBinding {Key=(int)Keys.S,Modifiers=7};shortcuts.FullscreenHotkey=new HotkeyBinding {Key=(int)Keys.S,Modifiers=7};
                Check(HotkeyRegistration.Validate(shortcuts)!=null,"撮影方法間の同じ組み合わせを重複として検出",log);
                shortcuts.FullscreenHotkey.Modifiers=3;Check(HotkeyRegistration.Validate(shortcuts)==null,"主キーが同じでも修飾キーが異なれば設定可能",log);
                shortcuts.WindowHotkey=new HotkeyBinding {Key=(int)Keys.S,Modifiers=7,Enabled=false};
                Check(HotkeyRegistration.Validate(shortcuts)==null,"個別に無効なショートカットは重複から除外",log);
                shortcuts.RegionHotkey.Key=(int)Keys.LControlKey;shortcuts.RegionHotkey.Modifiers=32;shortcuts.WindowHotkey=null;shortcuts.Normalize();
                Check(shortcuts.RegionHotkey.Key==(int)Keys.D1&&shortcuts.RegionHotkey.Modifiers==6&&shortcuts.WindowHotkey.Key==(int)Keys.D3&&!HotkeyBinding.AllowedKey((int)Keys.F12),"不正な主キー・修飾キーを補正し、予約されたF12を除外",log);
                TestNativeHotkeys(log);
                var bounds=new Rectangle(-900,-200,800,600);
                Check(PreviewForm.CornerHitTest(bounds,new Point(-877,-177),24)==13&&PreviewForm.CornerHitTest(bounds,new Point(-124,-177),24)==14&&PreviewForm.CornerHitTest(bounds,new Point(-877,376),24)==16&&PreviewForm.CornerHitTest(bounds,new Point(-124,376),24)==17,"四隅の拡大したサイズ変更判定・負座標",log);
                Check(PreviewForm.CornerHitTest(bounds,new Point(-500,0),24)==0&&PreviewForm.CornerHitTest(bounds,new Point(-901,-200),24)==0&&PreviewForm.CornerHitTest(bounds,new Point(-876,-176),24)==0,"中央・ウィンドウ外・判定範囲外を除外",log);
                Check(PreviewForm.CornerHitTest(bounds,new Point(-865,-165),36)==13,"150%表示のサイズ変更判定",log);
                var chrome=new Size(16,86);var source=new Size(800,480);var start=new Rectangle(-900,-200,816,566);var proposed=new Rectangle(-920,-220,716,586);
                var side=AspectResize.Constrain(proposed,2,start,source,chrome,new Size(100,60),new Size(1600,960));
                Check(side.Size==new Size(716,506),"左右の辺で画像幅に高さが追従・操作行の高さを除外",log);
                var vertical=AspectResize.Constrain(proposed,6,start,source,chrome,new Size(100,60),new Size(1600,960));
                Check(vertical.Size==new Size(849,586),"上下の辺で画像高さに幅が追従",log);
                bool anchors=true;
                for(int edge=1;edge<=8;edge++) {
                    var rect=AspectResize.Constrain(proposed,edge,start,source,chrome,new Size(100,60),new Size(1600,960));
                    bool left=edge==1||edge==4||edge==7,top=edge==3||edge==4||edge==5;
                    anchors&=(left?rect.Right==proposed.Right:rect.Left==proposed.Left)&&(top?rect.Bottom==proposed.Bottom:rect.Top==proposed.Top);
                    anchors&=Math.Abs((rect.Width-chrome.Width)*source.Height-(rect.Height-chrome.Height)*source.Width)<=source.Width;
                }
                Check(anchors,"四辺・四隅のドラッグで反対側の位置と画像比率を保持",log);
                Check(AspectResize.Fit(new Size(480,800),new Size(950,600))==new Size(360,600),"縦長画像を画面内に余白なく配置",log);
                var maximum=AspectResize.Constrain(new Rectangle(0,0,5016,5086),8,start,source,chrome,new Size(100,60),new Size(1200,720));
                Check(maximum.Size==new Size(1216,806),"拡大時も作業領域の上限と画像比率を保持",log);
                var timestamp=new DateTime(2026,12,10,13,24,35,678);
                var naming=Settings.Defaults();
                Check(Capture.FileName(naming,timestamp)=="Screenshot_2026-12-10_13-24-35-678.png","従来の既定ファイル名を保持",log);
                naming.FilenamePrefix="作業メモ";naming.FilenameStyle="Standard";
                Check(Capture.FileName(naming,timestamp)=="作業メモ_2026-12-10_13-24-35.png","日本語プレフィックスと年月日時分秒",log);
                naming.FilenameStyle="Compact";naming.FilenameTime=false;
                Check(Capture.FileName(naming,timestamp)=="作業メモ_20261210.png","コンパクト書式・年月日のみ",log);
                naming.FilenameDate=false;naming.FilenameTime=true;naming.Format="JPEG";
                Check(Capture.FileName(naming,timestamp)=="作業メモ_132435.jpg","時分秒のみ・JPEG拡張子",log);
                naming.FilenameStyle="Japanese";naming.FilenameDate=true;
                Check(Capture.FileName(naming,timestamp)=="作業メモ_2026年12月10日_13時24分35秒.jpg","日本語の日時書式",log);
                naming.FilenamePrefix="";naming.FilenameDate=false;naming.FilenameTime=false;
                Check(Capture.FileName(naming,timestamp)=="Screenshot.jpg","名前が空の場合の既定名",log);
                naming.FilenamePrefix="CON.txt";
                Check(Capture.FileName(naming,timestamp)=="_CON.txt.jpg"&&Capture.PrefixError("../other")!=null&&Capture.PrefixError("a:b")!=null,"予約名と使用できない文字の扱い",log);
                var custom=new Settings {FilenamePrefix="作業メモ",FilenameDateTimeFormat="yyyyMMdd_HHmmss"};
                Check(Capture.FileName(custom,timestamp)=="作業メモ_20261210_132435.png","自由入力の yyyyMMdd_HHmmss を保存名に反映",log);
                custom.FilenameDateTimeFormat="yyyyMMdd-HHmmss-fff";
                Check(Capture.FileName(custom,timestamp)=="作業メモ_20261210-132435-678.png","自由な区切りとミリ秒",log);
                custom.FilenameDateTimeFormat="'capture-'yyyyMMdd'T'HHmmss";custom.FilenamePrefix="";
                Check(Capture.FileName(custom,timestamp)=="capture-20261210T132435.png","書式内の引用符付き文字列",log);
                bool invalidFormats=true;foreach(string pattern in new[]{"yyyy/MM/dd","HH:mm:ss","yyyyMMdd_'","%","","''"})invalidFormats&=Capture.TimestampFormatError(pattern)!=null;
                Check(invalidFormats&&Capture.TimestampFormatError("yyyyMMdd_HHmmss")==null,"入力途中・不正書式・ファイル名に使えない区切りを検出",log);
                custom.FilenameDateTimeFormat="HH:mm:ss";custom.FilenameDate=false;custom.FilenameTime=false;
                Check(Capture.FileName(custom,timestamp)=="Screenshot.png","日時を付けない場合は書式を適用しない",log);
                custom.FilenameDate=true;custom.FilenameTime=true;custom.FilenamePrefix="作業メモ";custom.FilenameDateTimeFormat="yyyyMMdd_HHmmss";
                string legacy=Path.Combine(output,"legacy-settings.json");File.WriteAllText(legacy,"{\"Format\":\"PNG\",\"Copy\":true,\"AutoSave\":true,\"Hotkeys\":true}");var upgraded=Settings.Load(legacy);
                Check(upgraded.FilenamePrefix=="Screenshot"&&upgraded.FilenameDate&&upgraded.FilenameTime&&upgraded.FilenameStyle=="Milliseconds"&&upgraded.ImageQuality==100&&upgraded.RegionHotkey.DisplayName=="Ctrl+Shift+1"&&upgraded.FullscreenHotkey.DisplayName=="Ctrl+Shift+2"&&upgraded.WindowHotkey.DisplayName=="Ctrl+Shift+3"&&!upgraded.DarkMode&&!upgraded.StartWithWindows,"旧設定を移行し、ライトモード・自動起動オフ・従来のキーを維持",log);
                File.WriteAllText(legacy,"{\"Format\":\"PNG\",\"Copy\":true,\"AutoSave\":true,\"FilenameDate\":true,\"FilenameTime\":false,\"FilenameStyle\":\"Compact\"}");upgraded=Settings.Load(legacy);
                Check(upgraded.GetTimestampFormat()=="yyyyMMdd"&&Capture.FileName(upgraded,timestamp)=="Screenshot_20261210.png","以前の日付のみの設定を書式入力へ移行",log);
                var settings=new Settings {Folder=Path.Combine(output,"captures"),AutoSave=true,Copy=false,Delay=3,Format="PNG",Hotkeys=false,Tray=false,FilenamePrefix="テスト",FilenameDate=false,FilenameTime=false,FilenameStyle="Compact",FilenameDateTimeFormat="yyyy_MM_dd-HHmmss",ImageQuality=67};
                string config=Path.Combine(output,"settings.json");settings.Save(config);var loaded=Settings.Load(config);
                Check(loaded.Folder==settings.Folder&&!loaded.Copy&&loaded.Delay==3&&!loaded.Tray&&!loaded.Hotkeys&&loaded.FilenamePrefix=="テスト"&&!loaded.FilenameDate&&!loaded.FilenameTime&&loaded.FilenameStyle=="Compact"&&loaded.FilenameDateTimeFormat=="yyyy_MM_dd-HHmmss"&&loaded.ImageQuality==67,"画質・設定・自由入力書式の保存と再読込",log);
                settings.Delay=8;settings.Save(config);Check(Settings.Load(config).Delay==8,"既存設定の置換",log);
                var webpSettings=new Settings {Folder=Path.Combine(output,"webp-"+Guid.NewGuid().ToString("N")),Format="WebP",FilenamePrefix="WebPテスト",FilenameDateTimeFormat="yyyyMMdd_HHmmss"};
                webpSettings.Normalize();webpSettings.Save(config);
                Check(Settings.Load(config).Format=="WebP"&&Capture.FileName(webpSettings,timestamp)=="WebPテスト_20261210_132435.webp","WebP形式の設定保存・拡張子・自由入力の保存名",log);
                using(var webpImage=new Bitmap(19,13)) {
                    for(int y=0;y<webpImage.Height;y++)for(int x=0;x<webpImage.Width;x++)webpImage.SetPixel(x,y,Color.FromArgb((x+y)%4==0?0:(x+y)%3==0?96:255,x*13%256,y*21%256,(x*7+y*17)%256));
                    string webp=Capture.Save(webpImage,webpSettings,timestamp);
                    byte[] header=File.ReadAllBytes(webp);
                    Check(header.Length>12&&System.Text.Encoding.ASCII.GetString(header,0,4)=="RIFF"&&System.Text.Encoding.ASCII.GetString(header,8,4)=="WEBP","実際のWebPコンテナーとして保存",log);
                    using(var decoded=DecodeWebP(webp,output)) {
                        bool exact=decoded.Size==webpImage.Size;
                        for(int y=0;y<webpImage.Height&&exact;y++)for(int x=0;x<webpImage.Width;x++)exact&=decoded.GetPixel(x,y).ToArgb()==webpImage.GetPixel(x,y).ToArgb();
                        Check(exact,"独立したデコーダーで全画素と透明度の完全一致を確認",log);
                    }
                    string secondWebp=Capture.Save(webpImage,webpSettings,timestamp);
                    Check(secondWebp!=webp&&File.Exists(webp)&&Path.GetFileName(secondWebp)=="WebPテスト_20261210_132435_1.webp","WebPの同名連番保存",log);
                    string manual=Path.Combine(webpSettings.Folder,"manual.webp");ImageWriter.SaveAs(webpImage,manual,"WebP");
                    using(var decoded=DecodeWebP(manual,output))Check(decoded.Size==webpImage.Size,"名前を付けて保存のWebP出力",log);
                    Check(ImageWriter.FilterIndex(manual)==3&&ImageWriter.FilterFormat(3)=="WebP","保存ダイアログのWebP選択",log);
                    string lossy=Path.Combine(webpSettings.Folder,"alpha-quality50.webp");ImageWriter.SaveAs(webpImage,lossy,"WebP",50);
                    using(var decoded=DecodeWebP(lossy,output)) {
                        bool alpha=true;for(int y=0;y<webpImage.Height;y++)for(int x=0;x<webpImage.Width;x++)alpha&=decoded.GetPixel(x,y).A==webpImage.GetPixel(x,y).A;
                        Check(alpha,"WebPの品質を下げても透明度を保持",log);
                    }
                }
                using(var qualityImage=new Bitmap(128,96)) {
                    for(int y=0;y<qualityImage.Height;y++)for(int x=0;x<qualityImage.Width;x++)qualityImage.SetPixel(x,y,Color.FromArgb((x*7+y*11)%256,(x*3+y)%256,(y*5+x)%256));
                    foreach(string format in new[]{"JPEG","WebP"}) {
                        var options=new Settings {Folder=Path.Combine(output,"quality-"+Guid.NewGuid().ToString("N")),Format=format,ImageQuality=15};
                        string low=Capture.Save(qualityImage,options,timestamp),high=Path.Combine(options.Folder,"high"+ImageWriter.Extension(format));
                        ImageWriter.SaveAs(qualityImage,high,format,90);
                        using(var lowDecoded=format=="WebP"?DecodeWebP(low,output):new Bitmap(low))
                        using(var highDecoded=format=="WebP"?DecodeWebP(high,output):new Bitmap(high)) {
                            Check(lowDecoded.Size==qualityImage.Size&&highDecoded.Size==qualityImage.Size&&PixelError(qualityImage,highDecoded)<PixelError(qualityImage,lowDecoded),format+"の自動保存・手動保存で高品質ほど元画像との差が小さい",log);
                        }
                        Check(new FileInfo(low).Length<new FileInfo(high).Length,format+"の低品質設定でファイル容量を削減",log);
                    }
                    using(var low=new MemoryStream())using(var high=new MemoryStream()) {
                        ImageWriter.Write(qualityImage,low,"PNG",1);ImageWriter.Write(qualityImage,high,"PNG",100);
                        Check(Convert.ToBase64String(low.ToArray())==Convert.ToBase64String(high.ToArray()),"PNGは品質の値にかかわらず同一の画像を出力",log);
                    }
                }
                using(var image=new Bitmap(64,48)) {
                    using(var g=Graphics.FromImage(image))g.Clear(Color.MediumSeaGreen);
                    custom.Folder=Path.Combine(output,"custom-"+Guid.NewGuid().ToString("N"));
                    string customFirst=Capture.Save(image,custom,timestamp),customSecond=Capture.Save(image,custom,timestamp);
                    Check(Path.GetFileName(customFirst)=="作業メモ_20261210_132435.png"&&Path.GetFileName(customSecond)=="作業メモ_20261210_132435_1.png","自由入力書式で実ファイルを保存・同時刻の衝突を回避",log);
                    string png=Capture.Save(image,settings,timestamp);using(var read=new Bitmap(png))Check(read.Size==image.Size&&read.GetPixel(10,10).G==Color.MediumSeaGreen.G,"PNG保存・画像内容",log);
                    string second=Capture.Save(image,settings,timestamp);Check(second!=png&&File.Exists(png)&&new FileInfo(second).Length==new FileInfo(png).Length,"日時なし・同時刻でも既存ファイルを上書きせず連番で保存",log);
                    settings.Format="JPEG";string jpeg=Capture.Save(image,settings);using(var read=new Bitmap(jpeg))Check(read.Size==image.Size,"JPEG保存",log);
                    using(var crop=image.Clone(new Rectangle(5,8,30,20),System.Drawing.Imaging.PixelFormat.Format32bppArgb))Check(crop.Size==new Size(30,20),"選択範囲の切り出し",log);
                }
                settings.Delay=99;settings.Format="bad";settings.Copy=false;settings.AutoSave=false;settings.Normalize();Check(settings.Delay==10&&settings.Format=="PNG"&&!settings.AutoSave&&!settings.Copy,"設定値の補正・自動保存とコピーの両方オフを維持",log);
                settings.ImageQuality=-10;settings.Normalize();bool minimum=settings.ImageQuality==1;settings.ImageQuality=200;settings.Normalize();Check(minimum&&settings.ImageQuality==100,"画質設定を1〜100に補正",log);
                File.WriteAllLines(Path.Combine(output,"result.txt"),log.ToArray());Environment.ExitCode=0;
            }catch(Exception ex) {log.Add("FAIL: "+ex);File.WriteAllLines(Path.Combine(output,"result.txt"),log.ToArray());Environment.ExitCode=1;}
        }
        static void TestCapturePreferences(string output,System.Collections.Generic.List<string> log) {
            string file=Path.Combine(output,"capture-preferences.json");
            File.WriteAllText(file,"{\"AutoSave\":false,\"Copy\":false}");
            var legacy=Settings.Load(file);
            Check(legacy.ShowPreview&&!legacy.AutoSave&&!legacy.Copy,"旧設定はプレビュー表示オンで移行し、自動保存とコピーの選択を維持",log);
            bool roundtrip=true;
            for(int mask=0;mask<8;mask++) {
                var value=Settings.Defaults();value.AutoSave=(mask&1)!=0;value.Copy=(mask&2)!=0;value.ShowPreview=(mask&4)!=0;
                value.Normalize();value.Save(file);var loaded=Settings.Load(file);
                roundtrip&=loaded.AutoSave==((mask&1)!=0)&&loaded.Copy==((mask&2)!=0)&&loaded.ShowPreview==((mask&4)!=0);
            }
            Check(roundtrip,"自動保存・コピー・プレビューの全8通りを独立して保存・再読込",log);
        }
        static void TestAppearanceAndStartup(string output,System.Collections.Generic.List<string> log) {
            string directory=Path.Combine(output,"preferences-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            string file=Path.Combine(directory,"settings.json"),fakeRegistry=null;
            string executable=Path.Combine(Path.GetFullPath(directory),"app folder","ToruSnap.exe");
            var before=Settings.Defaults();var enabled=Settings.Defaults();enabled.DarkMode=true;enabled.StartWithWindows=true;
            StartupManager.SaveSettings(before,enabled,file,delegate {return fakeRegistry;},delegate(string value) {fakeRegistry=value;},executable);
            var loaded=Settings.Load(file);
            Check(loaded.DarkMode&&loaded.StartWithWindows&&fakeRegistry=="\""+executable+"\" --tray","テーマと自動起動設定を保存・空白を含むパスを引用しトレイ起動を指定",log);
            var disabled=Settings.Defaults();
            StartupManager.SaveSettings(enabled,disabled,file,delegate {return fakeRegistry;},delegate(string value) {fakeRegistry=value;},executable);
            Check(fakeRegistry==null&&!Settings.Load(file).StartWithWindows,"自動起動オフでアプリの登録を解除",log);
            StartupManager.SaveSettings(disabled,disabled,file,delegate {throw new Exception("不要なレジストリ読み取り");},delegate(string value) {throw new Exception("不要なレジストリ更新");},executable);
            Check(File.Exists(file),"自動起動オフの通常保存ではレジストリに触れない",log);
            fakeRegistry="previous registration";string blocker=Path.Combine(directory,"blocked");File.WriteAllText(blocker,"test");bool failed=false;
            try {StartupManager.SaveSettings(before,enabled,Path.Combine(blocker,"settings.json"),delegate {return fakeRegistry;},delegate(string value) {fakeRegistry=value;},executable);}catch(IOException) {failed=true;}
            Check(failed&&fakeRegistry=="previous registration","設定ファイル保存に失敗した場合は自動起動の変更を戻す",log);
            bool wasDark=Theme.Dark;
            try {
                Theme.SetDark(false);bool light=Contrast(Theme.Ink,Theme.Paper)>=7&&Contrast(Theme.Muted,Theme.Surface)>=4.5;
                Theme.SetDark(true);Check(light&&Contrast(Theme.Ink,Theme.Paper)>=7&&Contrast(Theme.Muted,Theme.Surface)>=4.5&&Contrast(Color.White,Theme.Primary)>=4.5,"ライト・ダーク両方の本文・補足・ボタンのコントラスト",log);
                var hidden=Settings.Defaults();hidden.Hotkeys=false;hidden.Tray=false;
                using(var main=new MainForm(hidden,true)) {main.Show();Application.DoEvents();Check(!main.Visible&&!main.ShowInTaskbar&&main.IsHandleCreated,"トレイ起動ではメイン画面とタスクバーボタンを表示しない",log);}
            }finally {Theme.SetDark(wasDark);}
        }
        static double Contrast(Color a,Color b) {double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+0.05)/(Math.Min(x,y)+0.05);}
        static double Luminance(Color color) {return 0.2126*Linear(color.R)+0.7152*Linear(color.G)+0.0722*Linear(color.B);}
        static double Linear(byte value) {double s=value/255.0;return s<=0.04045?s/12.92:Math.Pow((s+0.055)/1.055,2.4);}
        static long PixelError(Bitmap original,Bitmap decoded) {
            long sum=0;for(int y=0;y<original.Height;y++)for(int x=0;x<original.Width;x++) {Color a=original.GetPixel(x,y),b=decoded.GetPixel(x,y);sum+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);}return sum;
        }
        sealed class HotkeyTestWindow : NativeWindow,IDisposable {
            internal HotkeyTestWindow() {CreateHandle(new CreateParams {Caption="ToruSnap hotkey self-test",Parent=new IntPtr(-3)});}
            public void Dispose() {DestroyHandle();}
        }
        static void TestNativeHotkeys(System.Collections.Generic.List<string> log) {
            using(var owner=new HotkeyTestWindow())using(var probe=new HotkeyTestWindow()) {
                var reserved=new System.Collections.Generic.List<int>();var keys=new System.Collections.Generic.List<int>();
                try {
                    for(int key=(int)Keys.F24;key>=(int)Keys.F13&&keys.Count<2;key--) {
                        int id=9001+keys.Count;if(Native.RegisterHotKey(owner.Handle,id,0x4007,(uint)key)) {reserved.Add(id);keys.Add(key);}
                    }
                    Check(keys.Count==2,"ネイティブ検証用の複合修飾キーを登録",log);
                    Native.UnregisterHotKey(owner.Handle,9002);reserved.Remove(9002);
                    var settings=new Settings {RegionHotkey=new HotkeyBinding {Key=keys[1],Modifiers=7},FullscreenHotkey=new HotkeyBinding {Key=keys[0],Modifiers=7},WindowHotkey=new HotkeyBinding {Enabled=false,Key=(int)Keys.D3}};
                    Check(HotkeyRegistration.Probe(probe.Handle,settings)!=null,"Windowsへの実登録で使用中の組み合わせを検出",log);
                    bool released=Native.RegisterHotKey(owner.Handle,9002,0x4007,(uint)keys[1]);if(released)reserved.Add(9002);Check(released,"競合チェックが途中で失敗しても仮登録を解除",log);
                    foreach(int id in reserved)Native.UnregisterHotKey(owner.Handle,id);reserved.Clear();
                    Check(HotkeyRegistration.Probe(probe.Handle,settings)==null,"Ctrl+Alt+Shiftの複数修飾キーをWindowsに登録可能",log);
                    bool free=Native.RegisterHotKey(owner.Handle,9001,0x4007,(uint)keys[0]);if(free)reserved.Add(9001);Check(free,"競合チェック成功後も仮登録を解除",log);
                }finally {foreach(int id in reserved)Native.UnregisterHotKey(owner.Handle,id);}
            }
        }
        static Bitmap DecodeWebP(string input,string output) {
            string directory=Path.Combine(output,"decode-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            File.Copy(input,Path.Combine(directory,"input.webp"));
            string decoder=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","third-party","libwebp","dwebp.exe"));
            var start=new System.Diagnostics.ProcessStartInfo(decoder,"input.webp -o decoded.png -quiet") {WorkingDirectory=Path.GetFullPath(directory),UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden,RedirectStandardError=true};
            using(var process=System.Diagnostics.Process.Start(start)) {
                var error=process.StandardError.ReadToEndAsync();
                if(!process.WaitForExit(30000)) {process.Kill();process.WaitForExit();throw new Exception("WebPデコードがタイムアウトしました。");}
                if(process.ExitCode!=0)throw new Exception("WebPデコードに失敗: "+error.GetAwaiter().GetResult());
            }
            using(var image=new Bitmap(Path.Combine(directory,"decoded.png")))return (Bitmap)image.Clone();
        }
        static void Check(bool condition,string label,System.Collections.Generic.List<string> log) {if(!condition)throw new Exception(label);log.Add("PASS: "+label);}
    }
}
