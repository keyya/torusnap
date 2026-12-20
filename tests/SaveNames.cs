using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class SaveNamesTest {
        static int passed;
        static object Field(object target,string name) {return target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);}
        static void Check(bool value,string text) {if(!value)throw new Exception(text);passed++;Console.WriteLine("PASS: "+text);}
        static string Candidate(PreviewForm form) {using(var dialog=form.CreateSaveDialog())return dialog.FileName;}
        [STAThread]static int Main() {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try {
                string root=AppDomain.CurrentDomain.BaseDirectory;File.WriteAllText(Path.Combine(root,"portable.txt"),"test");
                string folder=Path.Combine(root,"captures");Directory.CreateDirectory(folder);
                var settings=Settings.Defaults();settings.Folder=folder;settings.FilenamePrefix="作業メモ";settings.FilenameDateTimeFormat="yyyyMMdd_HHmmss";settings.AutoSave=false;settings.Copy=false;settings.Hotkeys=false;settings.Tray=false;settings.ShowPreview=false;
                DateTime taken=new DateTime(2026,12,11,13,5,50);string name=Capture.FileName(settings,taken),stem=Path.GetFileNameWithoutExtension(name),original=Path.Combine(folder,name);
                using(var history=new CaptureHistory(2))using(var preview=new PreviewForm()) {
                    var bitmap=new Bitmap(320,200);using(var g=Graphics.FromImage(bitmap))g.Clear(Color.MediumPurple);
                    var entry=history.Add(bitmap,null,taken);preview.Display(entry.Image,null,"撮影画像",settings,taken,entry);
                    using(var dialog=preview.CreateSaveDialog())Check(dialog.FileName==original&&dialog.InitialDirectory==folder&&dialog.FilterIndex==1&&dialog.OverwritePrompt,"重複がなければ元の候補名と保存先・形式・上書き確認を維持");
                    File.WriteAllText(original,"original");
                    Check(Candidate(preview)==Path.Combine(folder,stem+"_1.png"),"同名ファイルがあれば末尾に_1を付けて表示");
                    File.WriteAllText(Path.Combine(folder,stem+"_1.png"),"one");File.WriteAllText(Path.Combine(folder,stem+"_3.png"),"three");
                    Check(Candidate(preview)==Path.Combine(folder,stem+"_2.png"),"連番に空きがあれば最初の空いている番号を使用");
                    Directory.CreateDirectory(Path.Combine(folder,stem+"_2.png"));
                    Check(Candidate(preview)==Path.Combine(folder,stem+"_4.png"),"同名のフォルダーも避けて候補を表示");
                    int count=Directory.GetFiles(folder).Length;using(var canceled=preview.CreateSaveDialog()) {}
                    Check(!entry.IsSaved&&entry.SavedPath==null&&Directory.GetFiles(folder).Length==count&&File.ReadAllText(original)=="original","候補の表示・キャンセルだけではファイルや保存状態を変更しない");
                    string firstPath;
                    using(var dialog=preview.CreateSaveDialog()) {firstPath=dialog.FileName;preview.SaveDialogSelection(dialog,Path.GetFileNameWithoutExtension(dialog.FileName),(string)Field(preview,"suggestedFilename"));}
                    using(var image=new Bitmap(firstPath))Check(image.Size==bitmap.Size&&image.GetPixel(10,10).ToArgb()==Color.MediumPurple.ToArgb(),"連番候補を確定すると正しい画像を新規保存");
                    Check(entry.IsSaved&&entry.SavedPath==firstPath&&File.ReadAllText(original)=="original"&&File.ReadAllText(Path.Combine(folder,stem+"_1.png"))=="one","保存成功後の状態を更新し、既存ファイルを維持");
                    Check(Candidate(preview)==Path.Combine(folder,stem+"_5.png"),"続けて保存すると_4_1ではなく_5を表示");
                    var second=history.Add(new Bitmap(320,200),null,taken.AddSeconds(1));preview.Display(second.Image,null,"撮影画像",settings,second.TakenAt,second);
                    preview.Display(entry.Image,entry.SavedPath,"保存済み",settings,entry.TakenAt,entry);
                    Check(Candidate(preview)==Path.Combine(folder,stem+"_5.png"),"履歴を切り替えても元の名前を基準に連番を提案");
                    using(var reopened=new PreviewForm()) {reopened.Display(entry.Image,entry.SavedPath,"保存済み",settings,entry.TakenAt,entry);Check(Candidate(reopened)==Path.Combine(folder,stem+"_5.png"),"プレビューを開き直しても連番の基準を維持");}
                    string other=Path.Combine(root,"別の保存先");Directory.CreateDirectory(other);
                    using(var dialog=preview.CreateSaveDialog()) {
                        string proposed=Path.GetFileNameWithoutExtension(dialog.FileName),baseName=(string)Field(preview,"suggestedFilename");
                        dialog.FileName=Path.Combine(other,"自分で付けた名前.jpg");dialog.FilterIndex=2;preview.SaveDialogSelection(dialog,proposed,baseName);
                    }
                    using(var dialog=preview.CreateSaveDialog())Check(dialog.InitialDirectory==other&&dialog.FileName==Path.Combine(other,"自分で付けた名前_1.jpg")&&dialog.FilterIndex==2,"手入力した名前と変更した保存先・形式を次の候補へ反映");
                    string beforePath=entry.SavedPath;bool failed=false;
                    try {preview.SaveTo(Path.Combine(root,"missing","failed.png"),"PNG");}catch(IOException) {failed=true;}
                    Check(failed&&entry.SavedPath==beforePath&&Candidate(preview)==Path.Combine(other,"自分で付けた名前_1.jpg"),"保存失敗時は以前の保存先と候補の基準を維持");
                    settings.Folder=Path.Combine(root,"missing-folder");preview.Display(second.Image,null,"撮影画像",settings,second.TakenAt,second);
                    using(var dialog=preview.CreateSaveDialog())Check(Directory.Exists(dialog.InitialDirectory)&&Path.IsPathRooted(dialog.FileName)&&!Directory.Exists(settings.Folder),"未作成の保存先は既存フォルダーへフォールバックし、勝手に作成しない");
                }
                foreach(string extension in new[]{".png",".jpg",".webp"}) {
                    string initial=Path.Combine(folder,"数字_20261211_130550"+extension);File.WriteAllText(initial,"keep");
                    Check(ImageWriter.AvailableSavePath(folder,Path.GetFileName(initial))==Path.Combine(folder,"数字_20261211_130550_1"+extension),"日時末尾の数字を変えずに連番を追加: "+extension);
                }
                L.SetLanguage("en");Check(ImageWriter.AvailableSavePath(folder,name)==Path.Combine(folder,stem+"_5.png"),"表示言語を変えても日本語の保存名と連番を維持");L.SetLanguage("ja");
                Application.ExitThread();Console.WriteLine("PASS count: "+passed);return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
        }
    }
}
