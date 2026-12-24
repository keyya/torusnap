using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class LanguageTest {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static int passed;
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
        static object Field(object target,string name) {return target.GetType().GetField(name,Private).GetValue(target);}
        static void Check(bool value,string message) {if(!value)throw new Exception(message);passed++;Console.WriteLine("PASS: "+message);}
        static IEnumerable<Control> Controls(Control parent) {
            foreach(Control child in parent.Controls) {yield return child;foreach(Control item in Controls(child))yield return item;}
        }
        static bool HasText(Control parent,string text) {foreach(Control child in Controls(parent))if(child.Text==text)return true;return false;}
        static void CheckLicenseDialog(AboutForm about,bool english,bool thirdParty) {
            var button=(Button)about.Controls.Find(thirdParty?"ThirdPartyNoticesButton":"TermsButton",true)[0];
            string title=thirdParty?(english?"Third-party licenses":"第三者ライセンス"):(english?"Terms of Use":"利用条件");
            Check(button.Text==title&&button.Visible&&button.Enabled,title+" のボタンを表示");
            Exception error=null;bool opened=false;
            using(var timer=new Timer {Interval=60}) {
                timer.Tick+=delegate {
                    LicenseTextForm dialog=null;
                    foreach(Form form in Application.OpenForms)if(form is LicenseTextForm) {dialog=(LicenseTextForm)form;break;}
                    if(dialog==null)return;
                    timer.Stop();opened=true;
                    try {
                        var box=(TextBox)dialog.Controls.Find(thirdParty?"ThirdPartyText":"TermsText",true)[0];
                        string expected=File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,thirdParty?ThirdPartyNotices.FileName:"LICENSE.txt"));
                        Check(dialog.Text==title&&box.ReadOnly&&box.Text.Replace("\r\n","\n")==expected.Replace("\r\n","\n"),title+" の内蔵全文を読み取り専用で表示");
                        Check(box.ForeColor==Theme.Ink&&box.BackColor==Theme.Field,title+" を選択中のテーマで表示");
                    }catch(Exception ex) {error=ex;}finally {dialog.Close();}
                };
                timer.Start();button.PerformClick();
            }
            if(error!=null)throw error;
            Check(opened&&about.Visible,title+" を閉じてバージョン情報に戻る");
        }
        static void Screenshot(Form form,string name) {
            Application.DoEvents();using(var bitmap=new Bitmap(form.Width,form.Height)) {form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));}
        }
        static void Save(SettingsForm form) {typeof(SettingsForm).GetMethod("Save",Private).Invoke(form,new object[]{null,EventArgs.Empty});Application.DoEvents();}
        static void About(MainForm main,string versionSuffix,bool fromTray) {
            Exception failure=null;bool opened=false,wasVisible=main.Visible,wasDark=Theme.Dark;
            var tray=(NotifyIcon)Field(main,"tray");Theme.SetDark(fromTray);
            if(fromTray)main.Hide();
            using(var timer=new Timer {Interval=100}) {
                timer.Tick+=delegate {
                    AboutForm dialog=null;foreach(Form form in Application.OpenForms)if(form is AboutForm) {dialog=(AboutForm)form;break;}
                    if(dialog==null)return;timer.Stop();opened=true;
                    try {
                        string caption=fromTray?"About ToruSnap":"ToruSnap のバージョン情報";
                        string label=fromTray?"Version ":"バージョン ";
                        Check(dialog.Text==caption+versionSuffix&&HasText(dialog,label+versionSuffix.Substring(2)),"バージョン情報に実行中の版情報を正しい言語で表示");
                        Check((bool)Field(main,"editingSettings")&&!IsWindowEnabled(main.Handle),"バージョン情報を開いている間はメイン画面の操作と撮影を停止");
                        Check(dialog.BackColor==(fromTray?Color.FromArgb(22,27,34):Color.FromArgb(245,247,249)),"バージョン情報に現在のライト／ダークモードを反映");
                        var link=(LinkLabel)dialog.Controls.Find("RepositoryLink",true)[0];
                        Check(link.Visible&&(string)link.Links[0].LinkData=="https://github.com/keyya/torusnap"&&link.LinkColor==Theme.Accent&&link.VisitedLinkColor==Theme.Accent,"バージョン情報にToruSnapのGitHubリンクを読みやすい色で表示");
                        Screenshot(dialog,fromTray?"about-en-dark":"about-ja-light");
                        CheckLicenseDialog(dialog,fromTray,false);
                        CheckLicenseDialog(dialog,fromTray,true);
                        ((Button)dialog.AcceptButton).PerformClick();
                    }catch(Exception ex) {failure=ex;dialog.Close();}
                };
                timer.Start();
                try {
                    if(fromTray)tray.ContextMenuStrip.Items["AboutMenuItem"].PerformClick();
                    else ((Button)main.Controls.Find("AboutButton",true)[0]).PerformClick();
                }finally {timer.Stop();Theme.SetDark(wasDark);}
            }
            if(failure!=null)throw failure;
            Check(opened&&!(bool)Field(main,"editingSettings")&&main.Visible==!fromTray,"バージョン情報を閉じると操作を再開し、トレイから開いた場合はメイン画面を表示しない");
            if(wasVisible)main.Show();
        }
        [STAThread] static int Main() {
            try {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                string root=AppDomain.CurrentDomain.BaseDirectory;File.WriteAllText(Path.Combine(root,"portable.txt"),"test");
                string versionSuffix=" v"+((AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(LanguageTest).Assembly,typeof(AssemblyInformationalVersionAttribute))).InformationalVersion;
                string file=Settings.FilePath;File.WriteAllText(file,"{\"AutoSave\":false,\"Copy\":false}");
                Check(Settings.Load(file).Language=="ja","旧設定の表示言語は日本語を維持");
                Check(!Settings.LoadCurrent().AutoSave&&!Settings.LoadCurrent().Copy,"改名後も同じフォルダーのポータブル設定を読み込む");
                string oldConfig=Path.Combine(root,"legacy-settings.json"),newConfig=Path.Combine(root,"renamed-settings.json");
                var oldSettings=Settings.Defaults();oldSettings.Language="en";oldSettings.AutoSave=false;oldSettings.Save(oldConfig);
                var migrated=Settings.LoadWithFallback(newConfig,oldConfig);
                Check(migrated.Language=="en"&&!migrated.AutoSave&&!File.Exists(newConfig),"新しい設定がない場合は旧設定を引き継ぐ");
                migrated.Language="ja";migrated.Save(newConfig);
                Check(Settings.LoadWithFallback(newConfig,oldConfig).Language=="ja"&&Settings.Load(oldConfig).Language=="en","新設定を優先し、旧設定ファイルを維持する");
                var options=Settings.Defaults();options.Language="invalid";options.Normalize();Check(options.Language=="ja","未対応の言語は日本語に補正");
                options.Hotkeys=false;options.Tray=false;options.AutoSave=false;options.Copy=false;options.Delay=3;
                options.FilenamePrefix="作業メモ";options.FilenameDateTimeFormat="yyyy年MM月dd日_HH時mm分ss秒";options.Save(file);
                string expectedName=Capture.FileName(options,new DateTime(2026,12,11,13,24,35));
                L.SetLanguage("ja");
                string openedUrl=null;
                using(var about=new AboutForm(delegate(string url) {openedUrl=url;})) {
                    about.Show();var link=(LinkLabel)about.Controls.Find("RepositoryLink",true)[0];
                    typeof(LinkLabel).GetMethod("OnLinkClicked",Private).Invoke(link,new object[]{new LinkLabelLinkClickedEventArgs(link.Links[0])});
                    Check(openedUrl=="https://github.com/keyya/torusnap"&&link.LinkVisited&&about.Visible,"リンクのクリックで正しいURLを開く処理を呼び、バージョン情報を維持");about.Close();
                }
                using(var main=new MainForm(options))using(var preview=new PreviewForm())using(var image=new Bitmap(800,480)) {
                    main.Show();preview.Display(image,null,"撮影画像",options);Application.DoEvents();
                    Check(main.Text=="ToruSnap"+versionSuffix&&preview.Text=="スクリーンショット — ToruSnap"+versionSuffix&&HasText(main,"設定")&&HasText(preview,"実寸表示"),"初期状態は日本語の画面で、タイトルにビルドのバージョンを表示");
                    About(main,versionSuffix,false);
                    using(var form=new SettingsForm(options)) {
                        form.Show();Application.DoEvents();var tabs=(TabControl)Field(form,"tabs");tabs.SelectedIndex=2;
                        Check(form.Text=="ToruSnap の設定"+versionSuffix,"日本語の設定画面もタイトルに同じバージョンを表示");
                        ((ComboBox)Field(form,"language")).SelectedIndex=1;
                        Check(L.Language=="ja"&&options.Language=="ja","言語の選択だけでは反映せず保存を待つ");
                        Screenshot(form,"settings-ja-appearance");Save(form);
                        Check(form.DialogResult==DialogResult.OK,"設定画面から英語への変更を保存できる");
                    }
                    Check(options.Language=="en"&&Settings.Load(file).Language=="en"&&L.Language=="en","英語の設定を保存・再読込して反映");
                    Check(main.Text=="ToruSnap"+versionSuffix&&HasText(main,"Settings")&&HasText(main,"Open preview"),"英語への切替後もメイン画面のタイトルのバージョンを維持");
                    Check(preview.Text=="Screenshot — ToruSnap"+versionSuffix&&HasText(preview,"Actual size")&&HasText(preview,"Always on top"),"プレビューは英語への切替後もタイトルのバージョンを維持");
                    var tray=(NotifyIcon)Field(main,"tray");
                    Check(tray.ContextMenuStrip.Items[0].Text=="Show ToruSnap"&&tray.ContextMenuStrip.Items[2].Text=="Select region"&&tray.ContextMenuStrip.Items["AboutMenuItem"].Text=="About"&&tray.ContextMenuStrip.Items[tray.ContextMenuStrip.Items.Count-1].Text=="Exit","バージョン情報を含むトレイメニューが英語に切り替わる");
                    About(main,versionSuffix,true);
                    var delay=(ComboBox)Field(main,"delay");
                    Check(delay.SelectedIndex==3&&delay.Items[0].ToString()=="None"&&delay.Items[3].ToString()=="3 s"&&options.Delay==3,"待ち時間の表示だけを翻訳し選択値を維持");
                    Check(Capture.FileName(options,new DateTime(2026,12,11,13,24,35))==expectedName,"日本語のプレフィックスと日時書式による保存名を変更しない");
                    Check(ImageWriter.DialogFilter.StartsWith("PNG image|")&&Capture.PrefixError("bad:name").StartsWith("The prefix"),"保存ダイアログの形式名と入力エラーを英語で表示");
                    var conflicting=Settings.Defaults();conflicting.FullscreenHotkey=HotkeyBinding.Default(0);
                    Check(HotkeyRegistration.Validate(conflicting)=="Select region and Full screen use the same shortcut (Ctrl+Shift+1).","ショートカットの競合メッセージを英語で表示");
                    Check(new KeyChoice(Keys.NumPad1,"テンキー 1").Name=="NumPad 1","テンキーの表示を英語に切り替える");
                    using(var overlay=new CaptureOverlay(image,new Rectangle(0,0,800,480),false)) {
                        Check(overlay.Text=="Select a region — ToruSnap"&&HasText(overlay,"Confirm (Enter)")&&HasText(overlay,"Cancel"),"範囲選択のタイトル・決定・キャンセルを英語で表示");
                        Screenshot(overlay,"overlay-en");
                    }
                    Screenshot(main,"main-en");Screenshot(preview,"preview-en");
                    using(var form=new SettingsForm(options)) {
                        form.Show();Application.DoEvents();var tabs=(TabControl)Field(form,"tabs");
                        Check(form.Text=="ToruSnap settings"+versionSuffix&&tabs.TabPages[0].Text=="Saving & images"&&tabs.TabPages[2].Text=="Appearance & startup","英語の設定画面もタイトルに同じバージョンを表示");
                        Check(((TextBox)Field(form,"prefix")).Text=="作業メモ"&&((ComboBox)Field(form,"filenameStyle")).Text==options.FilenameDateTimeFormat,"設定画面のユーザー入力を翻訳しない");
                        for(int tab=0;tab<tabs.TabPages.Count;tab++) {tabs.SelectedIndex=tab;Screenshot(form,"settings-en-"+tab);}
                        ((ComboBox)Field(form,"language")).SelectedIndex=0;form.Close();
                    }
                    Check(options.Language=="en"&&Settings.Load(file).Language=="en"&&L.Language=="en","キャンセルでは英語の設定と表示を維持");
                    string before=File.ReadAllText(file);L.SetLanguage("ja");L.SetLanguage("en");
                    Check(File.ReadAllText(file)==before&&options.Delay==3,"表示の再描画で設定ファイルを勝手に書き換えない");
                    using(var form=new SettingsForm(options)) {
                        form.Show();Application.DoEvents();((ComboBox)Field(form,"language")).SelectedIndex=0;Save(form);
                    }
                    Check(L.Language=="ja"&&Settings.Load(file).Language=="ja"&&main.Text=="ToruSnap"+versionSuffix&&preview.Text=="スクリーンショット — ToruSnap"+versionSuffix&&HasText(main,"設定")&&HasText(preview,"実寸表示"),"日本語へ戻してもバージョンを重複させず維持");
                    Check(preview.Visible&&preview.TopMost&&((Bitmap)Field(preview,"image")).Size==image.Size,"言語切替でプレビューの画像・表示・最前面設定を維持");
                    Screenshot(main,"main-ja");main.Close();preview.Close();
                }
                var restarted=Settings.Load(file);restarted.Language="en";restarted.Save(file);
                using(var main=new MainForm(Settings.Load(file))) {main.Show();Application.DoEvents();Check(L.Language=="en"&&HasText(main,"Settings"),"保存された英語設定で次回起動できる");main.Close();}
                L.SetLanguage("ja");Console.WriteLine("PASS count: "+passed);return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
        }
    }
}
