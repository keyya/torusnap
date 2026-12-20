using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class HistoryTest {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static int passed;
        static object Field(object value,string name) {return value.GetType().GetField(name,Private).GetValue(value);}
        static void Check(bool value,string text) {if(!value)throw new Exception(text);passed++;Console.WriteLine("PASS: "+text);}
        static Bitmap Picture(Color color) {var bitmap=new Bitmap(320,200);using(var graphics=Graphics.FromImage(bitmap))graphics.Clear(color);return bitmap;}
        static Button Button(Control root,string text) {
            foreach(Control child in root.Controls) {if(child is Button&&child.Text==text)return (Button)child;var result=Button(child,text);if(result!=null)return result;}return null;
        }
        static void Screenshot(Form form,string name) {
            Application.DoEvents();using(var bitmap=new Bitmap(form.Width,form.Height)) {form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));}
        }
        static void ChangeLimit(MainForm main,int limit,bool save,string screenshot) {
            bool opened=false;Exception error=null;
            using(var timer=new Timer {Interval=100}) {
                timer.Tick+=delegate {
                    SettingsForm dialog=null;foreach(Form form in Application.OpenForms)if(form is SettingsForm) {dialog=(SettingsForm)form;break;}
                    if(dialog==null)return;opened=true;timer.Stop();
                    try {
                        var tabs=(TabControl)Field(dialog,"tabs");tabs.SelectedIndex=tabs.TabPages.Count-1;
                        ((NumericUpDown)Field(dialog,"historyLimit")).Value=limit;
                        if(screenshot!=null)Screenshot(dialog,screenshot);
                        if(save)Button(dialog,L.Language=="en"?"Save":"保存する").PerformClick();else dialog.Close();
                    }catch(Exception ex) {error=ex;dialog.Close();}
                };
                timer.Start();Button(main,L.Language=="en"?"Settings":"設定").PerformClick();timer.Stop();
            }
            if(error!=null)throw error;if(!opened)throw new Exception("Settings did not open");
        }
        [STAThread] static int Main() {
            try {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                string root=AppDomain.CurrentDomain.BaseDirectory;File.WriteAllText(Path.Combine(root,"portable.txt"),"test");
                File.WriteAllText(Settings.FilePath,"{\"AutoSave\":false,\"Copy\":false}");
                Check(Settings.Load(Settings.FilePath).HistoryLimit==10,"旧設定を保持枚数10枚で移行");
                var invalid=Settings.Defaults();invalid.HistoryLimit=0;invalid.Normalize();bool lower=invalid.HistoryLimit==1;
                invalid.HistoryLimit=1000;invalid.Normalize();Check(lower&&invalid.HistoryLimit==50,"保持枚数を1〜50枚に補正");
                var options=Settings.Defaults();options.HistoryLimit=3;options.Hotkeys=false;options.Tray=false;options.AutoSave=false;options.Copy=false;options.ShowPreview=false;options.FilenamePrefix="履歴";options.FilenameDateTimeFormat="yyyyMMdd_HHmmss";options.Save(Settings.FilePath);
                CaptureEntry blue,green,red;CaptureHistory history;
                using(var main=new MainForm(options)) {
                    main.Show();Application.DoEvents();history=(CaptureHistory)Field(main,"history");
                    var start=new DateTime(2026,12,11,12,0,0);
                    main.RememberCapture(Picture(Color.Red),null,start);red=history.Items[0];
                    main.RememberCapture(Picture(Color.Green),null,start.AddSeconds(1));green=history.Items[0];
                    main.RememberCapture(Picture(Color.Blue),null,start.AddSeconds(2));blue=history.Items[0];
                    Check(history.Items.Count==3&&history.Items[0]==blue&&history.Items[2]==red&&red.Image.GetPixel(0,0).R==255,"未保存の3画像を新しい順に保持し、過去画像の内容を維持");
                    Check(Field(main,"preview")==null&&!Directory.Exists(options.Folder),"履歴の保持だけではプレビューを自動表示せず、画像ファイルも作らない");
                    var selector=(ComboBox)Field(main,"historySelector");selector.SelectedItem=red;Application.DoEvents();
                    Check(Field(main,"selectedCapture")==red&&((Bitmap)((PictureBox)Field(main,"thumbnail")).Image).GetPixel(10,10).R==255,"メイン画面から過去画像を選んでサムネイルを表示");
                    Button(main,"プレビューを開く").PerformClick();Application.DoEvents();
                    var preview=(PreviewForm)Field(main,"preview");var picker=(ComboBox)Field(preview,"historyPicker");
                    Check(preview.Visible&&picker.Visible&&picker.Items.Count==3&&((Bitmap)Field(preview,"image")).GetPixel(0,0).R==255,"選んだ過去画像をプレビューに表示し、履歴を選択できる");
                    Check((string)Field(preview,"suggestedFilename")=="履歴_20261211_120000.png","過去画像の撮影日時で保存名を生成");
                    picker.SelectedItem=green;Application.DoEvents();
                    Check(Field(main,"selectedCapture")==green&&((Bitmap)Field(preview,"image")).GetPixel(0,0).ToArgb()==Color.Green.ToArgb(),"プレビューの履歴選択で正しい画像へ切り替え、メイン画面と同期");
                    picker.SelectedItem=red;Application.DoEvents();string saved=Path.Combine(root,"saved-red.png");preview.SaveTo(saved,"PNG");
                    using(var image=new Bitmap(saved))Check(image.GetPixel(0,0).R==255&&image.GetPixel(0,0).B==0,"過去の画像を選んで手動保存すると、その画像の内容を保存");
                    Check(red.SavedPath==saved&&green.SavedPath==null&&selector.Text.Contains("保存済み")&&((Label)Field(main,"recentInfo")).Text=="saved-red.png","手動保存した画像だけを保存済みに更新");
                    bool failed=false;try {preview.SaveTo(Path.Combine(root,"missing","failure.png"),"PNG");}catch(IOException) {failed=true;}
                    Check(failed&&red.SavedPath==saved&&File.Exists(saved),"保存失敗時は既存の保存状態とファイルを維持");
                    Screenshot(main,"history-ja-main");Screenshot(preview,"history-ja-preview");
                    ChangeLimit(main,2,true,"history-ja-settings");
                    Check(options.HistoryLimit==2&&Settings.Load(Settings.FilePath).HistoryLimit==2&&history.Limit==2&&history.Items.Count==2,"設定画面で保持枚数を保存し、現在の履歴にも即時反映");
                    Check(red.Image==null&&File.Exists(saved),"上限から外れた画像を解放し、保存済みファイルは削除しない");
                    Check(Field(main,"selectedCapture")==blue&&((Bitmap)Field(preview,"image")).GetPixel(0,0).B==255,"選択中の古い画像を整理した場合は最新画像へ安全に切り替え");
                    ChangeLimit(main,4,true,null);
                    main.RememberCapture(Picture(Color.Yellow),null,start.AddSeconds(3));main.RememberCapture(Picture(Color.White),null,start.AddSeconds(4));
                    Check(history.Items.Count==4&&green.Image!=null,"保持枚数を増やすと追加した画像を新しい上限まで保持");
                    main.RememberCapture(Picture(Color.Black),null,start.AddSeconds(5));
                    Check(history.Items.Count==4&&green.Image==null&&history.Items[3]==blue,"上限を超えた次の撮影で最も古い画像だけを解放");
                    string before=File.ReadAllText(Settings.FilePath);ChangeLimit(main,1,false,null);
                    Check(history.Items.Count==4&&options.HistoryLimit==4&&File.ReadAllText(Settings.FilePath)==before,"保持枚数の変更をキャンセルすると画像と設定を維持");
                    options.Language="en";L.SetLanguage("en");
                    Check(selector.AccessibleName=="Capture history"&&selector.Text.Contains("Unsaved"),"言語変更後も履歴の選択と未保存表示を英語で維持");
                    Button(main,"Open preview").PerformClick();Theme.SetDark(true);
                    Screenshot(main,"history-en-main");Screenshot(preview,"history-en-preview");ChangeLimit(main,4,false,"history-en-settings");Theme.SetDark(false);
                    main.Close();Check(history.Items.Count==0&&blue.Image==null&&preview.IsDisposed,"アプリ終了時に履歴とプレビューの画像を解放");
                }
                using(var restarted=new MainForm(Settings.Load(Settings.FilePath))) {Check(((CaptureHistory)Field(restarted,"history")).Items.Count==0&&Settings.Load(Settings.FilePath).HistoryLimit==4,"次回起動は保持枚数の設定だけを引き継ぎ、画像履歴は持ち越さない");}
                using(var one=new CaptureHistory(1)) {var first=one.Add(Picture(Color.Red),null,DateTime.Now);one.Add(Picture(Color.Blue),null,DateTime.Now);Check(one.Items.Count==1&&first.Image==null,"保持枚数1枚でも新しい画像への置き換えと解放を行う");}
                L.SetLanguage("ja");Console.WriteLine("PASS count: "+passed);return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
        }
    }
}
