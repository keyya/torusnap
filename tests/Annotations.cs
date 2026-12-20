using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class AnnotationsTest {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static int passed;
        static object Field(object value,string name) {return value.GetType().GetField(name,Private).GetValue(value);}
        static void Invoke(object value,string name,params object[] args) {value.GetType().GetMethod(name,Private).Invoke(value,args);}
        static void Check(bool condition,string text) {if(!condition)throw new Exception(text);passed++;Console.WriteLine("PASS: "+text);}
        static Bitmap White(int width,int height) {var result=new Bitmap(width,height);using(var g=Graphics.FromImage(result))g.Clear(Color.White);return result;}
        static bool Red(Bitmap image,int x,int y) {var c=image.GetPixel(x,y);return c.R>200&&c.G<80&&c.B<80;}
        static void Shot(Form form,string name) {Application.DoEvents();using(var image=new Bitmap(form.Width,form.Height)) {form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));}}
        static Button FindButton(Control control,string text) {foreach(Control child in control.Controls) {if(child is Button&&child.Text==text)return (Button)child;var found=FindButton(child,text);if(found!=null)return found;}return null;}
        static void Tool(PreviewForm form,DrawingTool tool) {((ToolStrip)Field(form,"drawingBar")).Items["Tool"+tool].PerformClick();}
        static void DarkNumbers(PreviewForm form,string state) {
            foreach(string name in new[]{"strokeWidth","textSize"}) {
                var number=(NumericUpDown)Field(form,name);TextBoxBase editor=null;
                foreach(Control child in number.Controls)if(child is TextBoxBase)editor=(TextBoxBase)child;
                Check(number.ForeColor==Theme.Ink&&number.BackColor==Theme.Field&&editor!=null&&editor.ForeColor==Theme.Ink&&editor.BackColor==Theme.Field,state+": "+name+"の数値欄を明るい文字と暗い背景で表示");
                editor.SelectionLength=0;int bright=0,dark=0,area=0;
                using(var bitmap=new Bitmap(editor.Width,editor.Height)) {
                    editor.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                    for(int y=2;y<bitmap.Height-2;y++)for(int x=2;x<bitmap.Width-2;x++) {var pixel=bitmap.GetPixel(x,y);area++;if(pixel.R>160&&pixel.G>160&&pixel.B>160)bright++;if(pixel.R<100&&pixel.G<100&&pixel.B<120)dark++;}
                }
                Check(bright>=5&&dark>area/3,state+": "+name+"の数字が暗い背景に明るい画素で描画される");
            }
        }
        static Point Position(PreviewForm form,PointF point) {
            var picture=(PictureBox)Field(form,"picture");var image=(Bitmap)Field(form,"image");
            var rect=PreviewForm.ImageBounds(picture.ClientSize,image.Size,(bool)Field(form,"actualPixels"));
            return new Point((int)Math.Round(rect.X+point.X*rect.Width/image.Width),(int)Math.Round(rect.Y+point.Y*rect.Height/image.Height));
        }
        static void Mouse(PreviewForm form,string method,Point point) {Invoke(form,method,null,new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));}
        static void Drag(PreviewForm form,DrawingTool tool,params PointF[] points) {
            Tool(form,tool);Mouse(form,"DrawingMouseDown",Position(form,points[0]));
            for(int i=1;i<points.Length;i++)Mouse(form,"DrawingMouseMove",Position(form,points[i]));
            Mouse(form,"DrawingMouseUp",Position(form,points[points.Length-1]));Application.DoEvents();
        }
        static void EnterText(MainForm main,PreviewForm preview,bool accept,string text) {
            Exception error=null;bool opened=false;
            using(var timer=new Timer {Interval=80}) {
                timer.Tick+=delegate {
                    DrawingTextForm dialog=null;foreach(Form form in Application.OpenForms)if(form is DrawingTextForm) {dialog=(DrawingTextForm)form;break;}
                    if(dialog==null)return;opened=true;timer.Stop();
                    try {
                        Check((bool)Field(main,"editingSettings")&&!main.Enabled,"テキスト入力中は撮影操作とメイン画面での画像切替を一時停止");
                        ((TextBox)Field(dialog,"input")).Text=text;
                        if(accept)FindButton(dialog,L.T("追加")).PerformClick();else dialog.Close();
                    }catch(Exception ex) {error=ex;dialog.Close();}
                };
                timer.Start();Tool(preview,DrawingTool.Text);Mouse(preview,"DrawingMouseDown",Position(preview,new PointF(430,40)));timer.Stop();
            }
            if(error!=null)throw error;Check(opened&&!(bool)Field(main,"editingSettings")&&main.Enabled,"テキスト画面を閉じると撮影操作とメイン画面を復帰");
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
                string root=AppDomain.CurrentDomain.BaseDirectory;
                File.WriteAllText(Path.Combine(root,"portable.txt"),"test");L.SetLanguage("ja");
                var model=new AnnotationDocument();
                using(var original=White(400,240)) {
                    model.Add(new DrawingMark(DrawingTool.Ellipse,Color.Red,6,new[]{new PointF(20,20),new PointF(100,100)}));
                    model.Add(new DrawingMark(DrawingTool.Rectangle,Color.Red,6,new[]{new PointF(100,180),new PointF(20,120)}));
                    model.Add(new DrawingMark(DrawingTool.Arrow,Color.Red,6,new[]{new PointF(150,40),new PointF(230,80)}));
                    model.Add(new DrawingMark(DrawingTool.Pen,Color.Red,12,new[]{new PointF(150,140),new PointF(180,160),new PointF(220,120)}));
                    model.Add(new DrawingMark(DrawingTool.Pen,Color.Blue,10,new[]{new PointF(250,160)}));
                    using(var rendered=model.Render(original)) {
                        Check(Red(rendered,60,20)&&rendered.GetPixel(60,60).ToArgb()==Color.White.ToArgb(),"赤丸は外枠だけ描き、内部を塗りつぶさない");
                        Check(Red(rendered,60,120)&&rendered.GetPixel(60,150).ToArgb()==Color.White.ToArgb(),"逆方向へのドラッグでも四角を描画");
                        Check(Red(rendered,170,50)&&Red(rendered,226,78),"矢印の線と先端を描画");
                        Check(Red(rendered,180,160)&&Red(rendered,180,165),"筆の軌跡と指定した線の太さを反映");
                        Check(rendered.GetPixel(250,160).B==255&&rendered.GetPixel(250,160).R<80,"筆のクリックだけでも選んだ色で点を描画");
                        Check(original.GetPixel(60,20).ToArgb()==Color.White.ToArgb(),"元画像の画素を変更しない");
                    }
                    var snapshot=model.Snapshot();model.Clear();Check(model.Count==0&&model.CanUndo,"全消去後も元に戻せる");model.Undo();Check(model.Matches(snapshot),"全消去を元に戻すと全描画を復元");
                    model.Undo();Check(model.Count==4,"最後の書き込みだけを元に戻す");
                }
                var rect=PreviewForm.ImageBounds(new Size(600,600),new Size(800,400),false);
                var mapped=PreviewForm.ToImagePoint(new Point(150,225),rect,new Size(800,400));
                Check(rect.Y==150&&Math.Abs(mapped.X-200)<0.01&&Math.Abs(mapped.Y-100)<0.01,"縮小表示と余白を考慮して画像座標へ変換");
                Check(PreviewForm.ToImagePoint(new Point(-10,900),rect,new Size(800,400))==new PointF(0,399),"ドラッグが画像外へ出ても座標を画像内へ制限");
                var options=Settings.Defaults();options.Hotkeys=false;options.Tray=false;options.AutoSave=false;options.Copy=false;options.ShowPreview=false;options.Save(Settings.FilePath);
                using(var main=new MainForm(options)) {
                    main.Show();main.RememberCapture(White(800,480),null,DateTime.Now);var history=(CaptureHistory)Field(main,"history");var first=history.Items[0];
                    FindButton(main,"プレビューを開く").PerformClick();Application.DoEvents();var preview=(PreviewForm)Field(main,"preview");
                    var toolbar=(ToolStrip)Field(preview,"drawingBar");var editor=(Button)Field(preview,"editButton");
                    Check(editor.Text=="画像編集"&&!toolbar.Visible&&editor.Parent==((Button)Field(preview,"zoom")).Parent,"実寸表示と同じ行の画像編集ボタン、初期は描画ツール非表示");
                    int viewport=((Panel)Field(preview,"surface")).Height;editor.PerformClick();Application.DoEvents();
                    Check(toolbar.Visible&&Math.Abs(((Panel)Field(preview,"surface")).Height-viewport)<=2,"画像編集ボタンでツールを開き、画像の表示領域を維持");
                    Check(toolbar.Bottom<=((Panel)Field(preview,"surface")).Top,"描画ツールが画像に重ならずヘッダーの下に表示");
                    ((NumericUpDown)Field(preview,"strokeWidth")).Value=10;
                    Drag(preview,DrawingTool.Rectangle,new PointF(40,40),new PointF(240,180));
                    Check(first.Drawings.Count==1&&Red((Bitmap)Field(preview,"image"),140,40)&&Red((Bitmap)Field(preview,"image"),140,44),"実際のドラッグで指定した太さの図形をプレビューへ反映");
                    Check(first.Image.GetPixel(140,40).R==255&&first.Image.GetPixel(140,40).G==255,"プレビュー編集後も元画像を保持");
                    var thumb=(Bitmap)((PictureBox)Field(main,"thumbnail")).Image;
                    Check(Red(thumb,(int)(140.0*thumb.Width/800),(int)(40.0*thumb.Height/480)),"メイン画面のサムネイルにも描画を反映");
                    string saved=Path.Combine(root,"annotated.png");preview.SaveTo(saved,"PNG");
                    using(var exported=new Bitmap(saved))Check(exported.Size==first.Image.Size&&Red(exported,140,40),"保存画像に書き込みを含め、元の解像度を維持");
                    Check(first.IsSaved&&first.ToString().Contains("保存済み"),"書き込みを含む画像の保存成功で保存済みに更新");
                    Drag(preview,DrawingTool.Pen,new PointF(300,260),new PointF(340,280),new PointF(400,240));
                    Check(!first.IsSaved&&first.ToString().Contains("未保存"),"保存後に追加編集すると未保存へ更新");
                    using(var exported=new Bitmap(saved))Check(exported.GetPixel(340,280).G==255,"編集だけでは以前の保存済みファイルを変更しない");
                    bool failed=false;try {preview.SaveTo(Path.Combine(root,"missing","failed.png"),"PNG");}catch(IOException) {failed=true;}
                    Check(failed&&!first.IsSaved&&first.SavedPath==saved,"保存失敗では編集内容も以前の保存先も維持");
                    toolbar.Items["UndoDrawing"].PerformClick();Check(first.IsSaved&&first.Drawings.Count==1,"元に戻すと直前に保存した状態と保存済み表示を復元");
                    int before=first.Drawings.Count;EnterText(main,preview,false,"キャンセル");Check(first.Drawings.Count==before,"テキスト入力のキャンセルでは書き込まない");
                    ((NumericUpDown)Field(preview,"textSize")).Value=36;EnterText(main,preview,true,"確認用テキスト\r\nSample 123");
                    Check(first.Drawings.Count==before+1&&!first.IsSaved,"日本語・英語・複数行のテキストを追加");
                    int changed=0;var raster=(Bitmap)Field(preview,"image");for(int y=40;y<150;y++)for(int x=430;x<780;x++)if(raster.GetPixel(x,y).G<180)changed++;
                    Check(changed>100,"テキストが指定位置に画像として描画される");
                    Shot(preview,"editing-ja");
                    main.RememberCapture(White(800,480),null,DateTime.Now);var second=history.Items[0];
                    var picker=(ComboBox)Field(preview,"historyPicker");((ComboBox)Field(main,"historySelector")).SelectedItem=second;((ComboBox)Field(main,"historySelector")).SelectedItem=first;Application.DoEvents();
                    Check(first.Drawings.Count==2&&second.Drawings.Count==0&&Red((Bitmap)Field(preview,"image"),140,40),"履歴を切り替えても画像ごとの描画を保持し、他の画像へ混ざらない");
                    ((Button)Field(preview,"zoom")).PerformClick();Drag(preview,DrawingTool.Arrow,new PointF(40,360),new PointF(240,400));
                    Check(first.Drawings.Count==3&&(bool)Field(preview,"actualPixels"),"実寸表示でも画像上の同じ座標へ描画");
                    preview.SaveTo(saved,"PNG");
                    toolbar.Items["ClearDrawing"].PerformClick();Check(first.Drawings.Count==0&&!first.IsSaved&&((Bitmap)Field(preview,"image")).GetPixel(140,40).G==255,"描画のクリアで元画像へ戻り、未保存へ更新");
                    toolbar.Items["UndoDrawing"].PerformClick();Check(first.Drawings.Count==3&&first.IsSaved,"クリア後の元に戻すで保存した図形とテキストを復元");
                    L.SetLanguage("en");Theme.SetDark(true);Application.DoEvents();
                    Check(editor.Text=="Edit image"&&toolbar.Items["ToolPen"].Text=="Brush"&&toolbar.Items["ClearDrawing"].Text=="Clear drawings"&&toolbar.BackColor==Theme.Surface,"編集ボタンと描画ツールが英語・ダークモードに追従");
                    Tool(preview,DrawingTool.Text);DarkNumbers(preview,"ダークへ切替後");Shot(preview,"editing-en-dark");
                    viewport=((Panel)Field(preview,"surface")).Height;editor.PerformClick();Check(!toolbar.Visible&&Math.Abs(((Panel)Field(preview,"surface")).Height-viewport)<=2&&first.Drawings.Count==3,"画像編集を閉じても描画内容と表示領域を維持");
                    preview.Close();FindButton(main,"Open preview").PerformClick();Check(first.Drawings.Count==3&&Red((Bitmap)Field(preview= (PreviewForm)Field(main,"preview"),"image"),140,40),"プレビューを閉じて開き直しても描画を保持");
                    ((Button)Field(preview,"editButton")).PerformClick();((Button)Field(preview,"zoom")).PerformClick();var surface=(Panel)Field(preview,"surface");
                    Tool(preview,DrawingTool.Text);DarkNumbers(preview,"ダーク状態でプレビューを開いた後");
                    preview.MinimumSize=Size.Empty;preview.Size=new Size(450,320);Invoke(preview,"LayoutImage");surface.AutoScrollPosition=new Point(200,100);
                    Drag(preview,DrawingTool.Pen,new PointF(400,300),new PointF(460,340));
                    Check(first.Drawings.Count==4&&Red((Bitmap)Field(preview,"image"),430,320),"実寸表示のスクロール中も元の画像座標で描画");
                    var compactActions=(ToolStrip)Field(preview,"actionBar");
                    Check(compactActions.OverflowButton.Visible,"小さなウィンドウでは入りきらない操作をメニューに表示");
                    compactActions.OverflowButton.ShowDropDown();Application.DoEvents();
                    var saveButton=FindButton(compactActions.OverflowButton.DropDown,"Save as");
                    Check(saveButton!=null&&saveButton.Visible,"省略メニューからも名前を付けて保存にアクセス可能");compactActions.OverflowButton.HideDropDown();
                    Shot(preview,"editing-en-compact");
                    Tool(preview,DrawingTool.Text);var compactTools=(ToolStrip)Field(preview,"drawingBar");compactTools.OverflowButton.ShowDropDown();Application.DoEvents();
                    Theme.SetDark(false);Theme.SetDark(true);Application.DoEvents();DarkNumbers(preview,"省略メニューでモード切替後");compactTools.OverflowButton.HideDropDown();
                    main.Close();
                }
                L.SetLanguage("ja");Theme.SetDark(false);Console.WriteLine("PASS count: "+passed);return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
        }
    }
}
