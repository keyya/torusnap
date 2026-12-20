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
        static void Shoot(MainForm main) {
            var task=(Task)typeof(MainForm).GetMethod("Take",Private).Invoke(main,new object[]{1});
            var timeout=System.Diagnostics.Stopwatch.StartNew();
            while(!task.IsCompleted) {Application.DoEvents();System.Threading.Thread.Sleep(10);if(timeout.ElapsedMilliseconds>10000)throw new TimeoutException("capture");}
            task.GetAwaiter().GetResult();Application.DoEvents();
        }
        [STAThread] static int Main() {
            try {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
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
                Require(clipboardBefore==GetClipboardSequenceNumber(),"コピーオフの撮影でクリップボードを変更しない");
                return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
        }
    }
}
