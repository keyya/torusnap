using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class OcrTest {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static object Field(object value,string name) {return value.GetType().GetField(name,Private).GetValue(value);}
        static void Check(bool condition,string message) {
            if(!condition)throw new Exception(message);
            Console.WriteLine("PASS: "+message);
        }

        [STAThread] static int Main() {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            int result=1;
            using(var start=new Timer {Interval=10}) {
                start.Tick+=delegate {
                    start.Stop();
                    try {Run();result=0;}catch(Exception ex) {Console.WriteLine(ex);}
                    finally {Application.ExitThread();}
                };
                start.Start();Application.Run();
            }
            return result;
        }

        static void Run() {
            const string english="ToruSnap OCR test",japanese="日本語の読み取り";
            using(var image=new Bitmap(720,310))using(var font=new Font("Yu Gothic UI",33))using(var preview=new PreviewForm()) {
                using(var graphics=Graphics.FromImage(image)) {
                    graphics.Clear(Color.White);graphics.DrawString(english,font,Brushes.Black,30,35);
                    graphics.DrawString(japanese,font,Brushes.Black,30,185);
                }
                L.SetLanguage("en");Theme.SetDark(true);preview.Display(image,null,"撮影画像");
                ((Button)Field(preview,"editButton")).PerformClick();Application.DoEvents();
                var button=(ToolStripDropDownButton)Field(preview,"ocrButton");
                Check(button.Text=="Read text"&&button.DropDownItems[0].Text=="Read the whole image","OCRメニューの英語表示");
                CheckDialog(()=>button.DropDownItems[0].PerformClick(),english,"Recognized text",alternate:japanese);

                L.SetLanguage("ja");Theme.SetDark(false);Application.DoEvents();
                button.DropDownItems[1].PerformClick();
                Check((bool)Field(preview,"ocrSelecting")&&button.DropDownItems[1].Text=="範囲を選んで読み取る","日本語表示で範囲選択を開始");
                var picture=(PictureBox)Field(preview,"picture");
                var bounds=PreviewForm.ImageBounds(picture.ClientSize,image.Size,false);
                var left=new Point((int)(bounds.Left+8),(int)(bounds.Top+bounds.Height*0.54));
                var right=new Point((int)(bounds.Right-8),(int)(bounds.Bottom-5));
                Mouse(preview,"DrawingMouseDown",left);
                Mouse(preview,"DrawingMouseMove",right);
                CheckDialog(()=>Mouse(preview,"DrawingMouseUp",right),japanese,"文字の読み取り結果",english);
                Check(!((bool)Field(preview,"ocrSelecting"))&&((AnnotationDocument)Field(preview,"drawings")).Count==0,"範囲OCRでプレビュー画像を編集しない");
            }
            using(var blank=new Bitmap(300,100)) {
                using(var graphics=Graphics.FromImage(blank))graphics.Clear(Color.White);
                Check(OcrEngine.Read(blank,"eng")=="","白紙画像は空の結果を返す");
            }
        }

        static void Mouse(PreviewForm preview,string method,Point point) {
            preview.GetType().GetMethod(method,Private).Invoke(preview,new object[]{null,new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0)});
        }

        static void CheckDialog(Action open,string expected,string title,string excluded=null,string alternate=null) {
            bool verified=false,repeating=false;Exception error=null;
            using(var timer=new Timer {Interval=40}) {
                timer.Tick+=delegate {
                    OcrResultForm dialog=null;
                    foreach(Form form in Application.OpenForms)if(form is OcrResultForm) {dialog=(OcrResultForm)form;break;}
                    if(dialog==null||((bool)Field(dialog,"reading")))return;
                    try {
                        var text=(TextBox)Field(dialog,"result");var copy=(Button)Field(dialog,"copy");
                        if(repeating) {
                            Check(text.Text.Contains(alternate),"同じ結果画面で言語を切り替えて再読み取り");
                            verified=true;timer.Stop();dialog.Close();return;
                        }
                        Check(dialog.Text==title&&text.Text.Contains(expected)&&(excluded==null||!text.Text.Contains(excluded)),"読み取り結果: "+expected);
                        Check(!text.ReadOnly&&copy.Enabled,"結果は編集でき、全文をコピーできる");
                        text.Text="";Check(!copy.Enabled,"結果が空の場合はコピーを無効化");
                        text.Text=expected+"!";Check(copy.Enabled,"修正後の文字もコピー対象になる");
                        if(alternate!=null) {
                            repeating=true;((ComboBox)Field(dialog,"language")).SelectedIndex=0;
                            ((Button)Field(dialog,"read")).PerformClick();return;
                        }
                        verified=true;
                    }catch(Exception ex) {error=ex;}
                    timer.Stop();dialog.Close();
                };
                timer.Start();open();timer.Stop();
            }
            if(error!=null)throw error;
            if(!verified)throw new Exception("OCR result dialog did not open");
        }
    }
}
