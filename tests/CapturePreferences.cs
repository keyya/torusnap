using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ToruSnap {
    // Runs in an isolated portable directory; never writes the user's settings or clipboard.
    internal static class CapturePreferencesTest {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        static object Field(object value,string name) {return value.GetType().GetField(name,Private).GetValue(value);}
        static void Require(bool condition,string message) {if(!condition)throw new Exception(message);Console.WriteLine("PASS: "+message);}
        static void Shoot(MainForm main,int kind=1) {
            var task=(Task)typeof(MainForm).GetMethod("Take",Private).Invoke(main,new object[]{kind});
            var timeout=System.Diagnostics.Stopwatch.StartNew();
            while(!task.IsCompleted) {Application.DoEvents();System.Threading.Thread.Sleep(10);if(timeout.ElapsedMilliseconds>10000)throw new TimeoutException("capture");}
            task.GetAwaiter().GetResult();Application.DoEvents();
        }
        static void ClickRepeat(MainForm main,Action click,Size expected) {
            var previous=Field(main,"selectedCapture");click();
            var timeout=System.Diagnostics.Stopwatch.StartNew();
            while((bool)Field(main,"busy")) {Application.DoEvents();System.Threading.Thread.Sleep(10);if(timeout.ElapsedMilliseconds>10000)throw new TimeoutException("repeat capture");}
            Application.DoEvents();
            var entry=(CaptureEntry)Field(main,"selectedCapture");
            Require(entry!=previous&&entry.Image.Size==expected,"再撮影の操作から同じ範囲の新しい画像を取得");
        }
        static void SelectRegion(MainForm main,int kind,Rectangle selection,bool confirm) {
            bool opened=false;
            using(var timer=new Timer {Interval=50}) {
                timer.Tick+=delegate {
                    foreach(Form form in Application.OpenForms)if(form is CaptureOverlay) {
                        var overlay=(CaptureOverlay)form;opened=true;timer.Stop();
                        if(!confirm) {overlay.DialogResult=DialogResult.Cancel;overlay.Close();return;}
                        var local=selection;local.Offset(-overlay.Bounds.X,-overlay.Bounds.Y);
                        typeof(CaptureOverlay).GetField("selection",Private).SetValue(overlay,local);
                        typeof(CaptureOverlay).GetMethod("Confirm",Private).Invoke(overlay,null);return;
                    }
                };
                timer.Start();Shoot(main,kind);timer.Stop();
            }
            Require(opened,"範囲選択画面を開く");
        }
        static void TestRepeatRegion(Settings settings) {
            settings.AutoSave=false;settings.Copy=false;settings.ShowPreview=false;settings.Hotkeys=false;
            Rectangle bounds=SystemInformation.VirtualScreen;
            var region=new Rectangle(bounds.Left+20,bounds.Top+30,120,80);
            var nextRegion=new Rectangle(bounds.Left+40,bounds.Top+50,160,90);
            Require(Capture.ValidRegion(new Rectangle(-400,-100,200,100),new Rectangle(-500,-200,800,600)),"負座標モニターの絶対撮影範囲を有効として扱う");
            Require(!Capture.ValidRegion(new Rectangle(-501,0,20,20),new Rectangle(-500,-200,800,600))&&!Capture.ValidRegion(Rectangle.Empty,bounds)&&!Capture.ValidRegion(new Rectangle(0,0,int.MaxValue,int.MaxValue),bounds),"未登録・画面外・不正な撮影範囲を拒否");
            var defaults=Settings.Defaults();Require(!defaults.RepeatRegionHotkey.Enabled&&defaults.RepeatRegionHotkey.DisplayName=="Ctrl+Shift+4","前回の範囲のショートカットは初期状態で無効");
            defaults.RepeatRegionHotkey=HotkeyBinding.Default(0);Require(HotkeyRegistration.Validate(defaults)!=null,"再撮影のショートカットも既存のキーとの重複を検出");
            settings.LastRegion=Rectangle.Empty;
            using(var main=new MainForm(settings)) {
                main.Show();Application.DoEvents();
                SelectRegion(main,3,region,true);
                var first=(CaptureEntry)Field(main,"selectedCapture");
                Require(settings.LastRegion==region&&Settings.Load(Settings.FilePath).LastRegion==region&&first.Image.Size==region.Size,"初回の再撮影は範囲選択を開き、確定した絶対座標を保存する");
                Shoot(main,3);var second=(CaptureEntry)Field(main,"selectedCapture");
                Require(second!=first&&second.Image.Size==region.Size&&settings.LastRegion==region,"再撮影は選択画面を開かず同じ寸法の新しい画像を履歴へ追加");
                SelectRegion(main,0,nextRegion,false);Require(settings.LastRegion==region&&Field(main,"selectedCapture")==second,"範囲選択をキャンセルしても前回の範囲と履歴を維持");
                Shoot(main,1);Require(settings.LastRegion==region,"全画面撮影は前回の範囲を変更しない");
                SelectRegion(main,0,nextRegion,true);Require(settings.LastRegion==nextRegion&&Settings.Load(Settings.FilePath).LastRegion==nextRegion,"新しい範囲撮影で登録範囲を更新");
                main.Close();
            }
            settings=Settings.Load(Settings.FilePath);
            using(var form=new SettingsForm(settings)) {
                form.Show();Application.DoEvents();
                var editors=(HotkeyEditor[])Field(form,"shortcutEditors");
                editors[3].SetBinding(new HotkeyBinding {Enabled=true,Key=(int)Keys.F9,Modifiers=15});
                typeof(SettingsForm).GetMethod("Save",Private).Invoke(form,new object[]{null,EventArgs.Empty});
                Require(form.DialogResult==DialogResult.OK&&Settings.Load(Settings.FilePath).LastRegion==nextRegion&&Settings.Load(Settings.FilePath).RepeatRegionHotkey.DisplayName=="Ctrl+Alt+Shift+Win+F9","設定保存で撮影範囲と複数修飾キーのショートカットを保持");
            }
            using(var main=new MainForm(Settings.Load(Settings.FilePath))) {
                main.Show();Application.DoEvents();
                ClickRepeat(main,((Button)Field(main,"repeatRegionButton")).PerformClick,nextRegion.Size);
                ClickRepeat(main,((ToolStripMenuItem[])Field(main,"captureMenu"))[3].PerformClick,nextRegion.Size);
                Require(((CaptureEntry)Field(main,"selectedCapture")).Image.Size==nextRegion.Size,"アプリを開き直しても同じ範囲で再撮影");
                L.SetLanguage("en");Require(((Button)Field(main,"repeatRegionButton")).Text=="Last region"&&((ToolStripMenuItem[])Field(main,"captureMenu"))[3].Text=="Last region","再撮影ボタンとタスクトレイの英語表示");
                var live=(Settings)Field(main,"settings");live.LastRegion=new Rectangle(bounds.Right+5,bounds.Bottom+5,100,100);
                SelectRegion(main,3,region,true);Require(live.LastRegion==region,"画面外の範囲を再撮影すると新しい範囲を選択できる");
                main.Close();L.SetLanguage("ja");
            }
        }
        [STAThread] static int Main() {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            int result=1;
            using(var start=new Timer {Interval=10}) {
                start.Tick+=delegate {start.Stop();result=Run();Application.ExitThread();};start.Start();Application.Run();
            }
            return result;
        }
        static int Run() {
            try {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"portable.txt"),"test");
                var settings=Settings.Defaults();settings.AutoSave=false;settings.Copy=false;settings.Hotkeys=false;settings.Tray=false;
                using(var form=new SettingsForm(settings)) {
                    form.Show();Application.DoEvents();
                    using(var screenshot=new Bitmap(form.Width,form.Height)) {form.DrawToBitmap(screenshot,new Rectangle(Point.Empty,screenshot.Size));screenshot.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings-layout.png"));}
                    ((CheckBox)Field(form,"showPreview")).Checked=false;
                    typeof(SettingsForm).GetMethod("Save",Private).Invoke(form,new object[]{null,EventArgs.Empty});Application.DoEvents();
                    Require(form.DialogResult==DialogResult.OK,"設定画面で自動保存・コピー・プレビューをすべてオフにして保存できる");
                }
                var loaded=Settings.Load(Settings.FilePath);
                Require(!loaded.AutoSave&&!loaded.Copy&&!loaded.ShowPreview,"設定画面で保存したすべてオフを再読込できる");
                uint clipboardBefore=GetClipboardSequenceNumber();
                using(var main=new MainForm(loaded)) {
                    main.Show();Application.DoEvents();Shoot(main);
                    Require(((CaptureEntry)Field(main,"selectedCapture")).Image!=null&&Field(main,"preview")==null,"すべてオフでも最新画像を保持し、プレビューを自動表示しない");
                    Require(!Directory.Exists(loaded.Folder),"自動保存オフの撮影で画像フォルダーやファイルを作らない");
                    typeof(MainForm).GetMethod("ShowPreview",Private).Invoke(main,null);Application.DoEvents();
                    var preview=(PreviewForm)Field(main,"preview");
                    Require(preview.Visible,"プレビュー自動表示オフでも最新画像を手動で開ける");
                    Shoot(main);
                    Require(!preview.Visible,"手動で開いたプレビューも次の撮影後に自動で再表示されない");
                    loaded.ShowPreview=true;Shoot(main);
                    Require(preview.Visible,"自動保存とコピーがオフでもプレビュー表示オンを反映する");
                    string manual=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"manual.png");
                    ImageWriter.SaveAs(((CaptureEntry)Field(main,"selectedCapture")).Image,manual,"PNG");
                    using(var image=new Bitmap(manual))Require(image.Size==((CaptureEntry)Field(main,"selectedCapture")).Image.Size,"保持した撮影画像を手動保存できる");
                    loaded.AutoSave=true;loaded.ShowPreview=false;loaded.FilenameDate=false;loaded.FilenameTime=false;loaded.FilenamePrefix="Repeated";
                    Shoot(main);string original=((CaptureEntry)Field(main,"selectedCapture")).SavedPath;string originalBytes=Convert.ToBase64String(File.ReadAllBytes(original));
                    Shoot(main);var repeated=(CaptureEntry)Field(main,"selectedCapture");
                    Require(Path.GetFileName(repeated.SavedPath)=="Repeated_1.png"&&Convert.ToBase64String(File.ReadAllBytes(original))==originalBytes,"自動保存の既存の連番処理と元ファイルを維持");
                    typeof(MainForm).GetMethod("ShowPreview",Private).Invoke(main,null);
                    using(var dialog=preview.CreateSaveDialog())Require(dialog.FileName==Path.Combine(loaded.Folder,"Repeated_2.png"),"自動保存で連番になった画像も名前を付けて保存で_2を提案");
                    main.Close();
                }
                TestRepeatRegion(loaded);
                Require(clipboardBefore==GetClipboardSequenceNumber(),"コピーオフの撮影でクリップボードを変更しない");
                return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
        }
    }
}
