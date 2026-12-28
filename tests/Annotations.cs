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
        static Bitmap Stripes(int width,int height) {
            var result=White(width,height);
            using(var g=Graphics.FromImage(result))for(int x=0;x<width;x+=8)g.FillRectangle(Brushes.Black,x,0,4,height);
            return result;
        }
        static DrawingMark Effect(DrawingTool tool,int strength,PointF first,PointF last) {
            return new DrawingMark(tool,Color.Red,4,new[]{first,last},effectStrength:strength);
        }
        static bool Gray(Color pixel) {return pixel.R>20&&pixel.R<235&&pixel.R==pixel.G&&pixel.G==pixel.B&&pixel.A==255;}
        static void PictureMouse(PictureBox picture,string method,MouseButtons button,Point point) {
            var args=new MouseEventArgs(button,1,point.X,point.Y,0);
            typeof(Control).GetMethod("OnMouse"+method,Private).Invoke(picture,new object[]{args});
        }
        static void TestPreviewGestures() {
            using(var original=White(800,480))using(var form=new PreviewForm()) {
                form.Display(original,null,"撮影画像");Application.DoEvents();
                var picture=(PictureBox)Field(form,"picture");var surface=(Panel)Field(form,"surface");
                var bar=(Panel)Field(form,"bar");var footer=(Panel)Field(form,"footer");
                var drawing=(ToolStrip)Field(form,"drawingBar");var edit=(Button)Field(form,"editButton");
                var point=new Point(90,72);
                var start=form.Bounds;
                PictureMouse(picture,"Down",MouseButtons.Left,point);
                PictureMouse(picture,"Move",MouseButtons.Left,new Point(110,82));
                PictureMouse(picture,"Move",MouseButtons.Left,new Point(95,77));
                PictureMouse(picture,"Up",MouseButtons.Left,point);
                Check(form.Left==start.Left+25&&form.Top==start.Top+15&&form.Size==start.Size&&!picture.Capture,"画像を左ドラッグしてプレビュー全体を移動し、離すと停止");
                var moved=form.Bounds;
                PictureMouse(picture,"Move",MouseButtons.None,new Point(10,10));
                Check(form.Bounds==moved,"左ボタンを離した後はカーソルに追従しない");
                PictureMouse(picture,"Down",MouseButtons.Left,point);
                picture.Capture=false;
                PictureMouse(picture,"Move",MouseButtons.Left,new Point(150,110));
                Check(form.Bounds==moved,"ドラッグ中にマウスキャプチャを失ったら移動を中止");
                var view=surface.RectangleToScreen(surface.ClientRectangle);
                PictureMouse(picture,"Click",MouseButtons.Right,point);Application.DoEvents();
                Check(form.FormBorderStyle==FormBorderStyle.None&&!bar.Visible&&!footer.Visible&&!drawing.Visible&&form.ClientSize==picture.Size,"右クリックで枠・操作バー・フッターを隠し画像だけを表示");
                Check(form.Bounds==view&&form.TopMost,"画像だけの表示でも画像の位置と大きさ・最前面を維持");
                var hover=Message.Create(picture.Handle,0x0200,IntPtr.Zero,new IntPtr((3<<16)|3));
                Check(form.PreFilterMessage(ref hover),"画像だけの表示でも四隅のサイズ変更を優先");
                var location=form.Location;
                PictureMouse(picture,"Down",MouseButtons.Left,point);
                PictureMouse(picture,"Move",MouseButtons.Left,new Point(74,64));
                PictureMouse(picture,"Up",MouseButtons.Left,point);
                Check(form.Left==location.X-16&&form.Top==location.Y-8,"画像だけを表示中も左ドラッグで移動");
                PictureMouse(picture,"Click",MouseButtons.Right,point);Application.DoEvents();
                Check(form.FormBorderStyle==FormBorderStyle.Sizable&&bar.Visible&&footer.Visible&&!drawing.Visible&&form.Size==start.Size,"再度右クリックで通常のプレビューに戻る");
                edit.PerformClick();Application.DoEvents();
                var rect=form.Bounds;
                PictureMouse(picture,"Down",MouseButtons.Left,point);
                PictureMouse(picture,"Move",MouseButtons.Left,new Point(210,160));
                PictureMouse(picture,"Up",MouseButtons.Left,new Point(210,160));
                var document=(AnnotationDocument)Field(form,"drawings");
                Check(form.Bounds==rect&&document.Count==1,"編集中の左ドラッグはウィンドウを動かさず描画する");
                PictureMouse(picture,"Click",MouseButtons.Right,point);Application.DoEvents();
                Check(!drawing.Visible&&form.FormBorderStyle==FormBorderStyle.None&&document.Count==1,"画像だけの表示では描画ツールを隠し、編集結果を保持");
                var bare=form.Location;
                PictureMouse(picture,"Down",MouseButtons.Left,point);
                PictureMouse(picture,"Move",MouseButtons.Left,new Point(102,77));
                PictureMouse(picture,"Up",MouseButtons.Left,point);
                Check(form.Location==new Point(bare.X+12,bare.Y+5)&&document.Count==1,"編集中から画像だけに切り替えると、描画せずに移動できる");
                PictureMouse(picture,"Click",MouseButtons.Right,point);Application.DoEvents();
                Check(drawing.Visible&&document.Count==1&&form.Size==rect.Size,"通常表示に戻すと編集ツールとウィンドウサイズが復元");
                edit.PerformClick();((Button)Field(form,"zoom")).PerformClick();Application.DoEvents();
                form.MinimumSize=Size.Empty;form.Size=new Size(470,330);Application.DoEvents();
                surface.AutoScrollPosition=new Point(120,80);var scroll=surface.AutoScrollPosition;
                PictureMouse(picture,"Click",MouseButtons.Right,point);Application.DoEvents();
                Check(!surface.AutoScroll&&picture.Dock==DockStyle.Fill,"実寸表示のスクロールバーを隠して全体を表示");
                PictureMouse(picture,"Click",MouseButtons.Right,point);Application.DoEvents();
                Check((bool)Field(form,"actualPixels")&&surface.AutoScrollPosition==scroll&&scroll.X<0,"実寸表示のスクロール位置を復元");
                PictureMouse(picture,"Click",MouseButtons.Right,point);
                using(var portrait=White(280,420))form.Display(portrait,null,"撮影画像");
                Application.DoEvents();
                Check(form.FormBorderStyle==FormBorderStyle.None&&!bar.Visible&&!footer.Visible&&picture.Size==form.ClientSize,"次の撮影でも画像のみの表示を維持");
                PictureMouse(picture,"Click",MouseButtons.Right,point);Application.DoEvents();
                Check(bar.Visible&&footer.Visible&&!((bool)Field(form,"actualPixels")),"新しい画像には以前の実寸表示やスクロール位置を引き継がない");
                form.Close();
            }
        }
        static void TestCrop() {
            using(var original=Stripes(64,48)) {
                var model=new AnnotationDocument();
                model.Add(Effect(DrawingTool.Mosaic,8,new PointF(8,8),new PointF(24,24)));
                model.Add(Effect(DrawingTool.Crop,12,new PointF(40,32),new PointF(8,8)));
                using(var cropped=model.Render(original)) {
                    Check(cropped.Size==new Size(32,24)&&model.RenderedSize(original.Size)==cropped.Size,"逆方向のトリミングで正確な範囲と寸法を取得");
                    Check(Gray(cropped.GetPixel(2,2))&&cropped.GetPixel(28,2).ToArgb()==original.GetPixel(36,10).ToArgb(),"トリミング前の加工と元画像の画素を保持");
                }
                model.Add(new DrawingMark(DrawingTool.Pen,Color.Red,4,new[]{new PointF(20,12)}));
                model.Add(Effect(DrawingTool.Crop,12,new PointF(16,8),new PointF(40,30)));
                using(var cropped=model.Render(original))Check(cropped.Size==new Size(16,16)&&Red(cropped,4,4),"追加描画は切り出し後の座標を使用し、再トリミングと端の制限に対応");
                model.Undo();using(var cropped=model.Render(original))Check(cropped.Size==new Size(32,24)&&Red(cropped,20,12),"再トリミングを元に戻すと寸法と描画が復元");
                model.Clear();using(var restored=model.Render(original))Check(restored.Size==original.Size&&restored.GetPixel(8,8).ToArgb()==original.GetPixel(8,8).ToArgb(),"編集のクリアで元の画像を復元");
                model.Undo();Check(model.RenderedSize(original.Size)==new Size(32,24),"編集クリアを元に戻すとトリミングも復元");
            }
        }
        static void TestPixelEffects() {
            using(var original=Stripes(64,48)) {
                var model=new AnnotationDocument();
                model.Add(Effect(DrawingTool.Mosaic,8,new PointF(32,32),new PointF(8,8)));
                using(var result=model.Render(original)) {
                    Check(result.GetPixel(8,12).R==127&&result.GetPixel(15,15).R==127,"逆方向のモザイクは選択範囲内のブロックを平均化");
                    Check(result.GetPixel(7,12).ToArgb()==original.GetPixel(7,12).ToArgb()&&result.GetPixel(32,12).ToArgb()==original.GetPixel(32,12).ToArgb(),"モザイクの選択範囲外を変更しない");
                }
                var finer=new AnnotationDocument();finer.Add(Effect(DrawingTool.Mosaic,4,new PointF(8,8),new PointF(32,32)));
                using(var result=finer.Render(original))Check(result.GetPixel(8,12).R==0&&result.GetPixel(12,12).R==255,"モザイクの強度はブロックの大きさに反映");
                model.Add(Effect(DrawingTool.Blur,5,new PointF(40,8),new PointF(64,48)));
                using(var result=model.Render(original)) {
                    Check(Gray(result.GetPixel(50,20))&&Gray(result.GetPixel(63,47)),"ぼかしを画像の右端・下端まで適用");
                    Check(result.GetPixel(10,12).R==127&&result.GetPixel(39,20).ToArgb()==original.GetPixel(39,20).ToArgb(),"モザイクとぼかしを別々の範囲に併用");
                }
                Check(original.GetPixel(8,12).R==0&&original.GetPixel(12,12).R==255,"加工後も元画像を維持");
                model.Undo();
                using(var result=model.Render(original))Check(result.GetPixel(50,20).ToArgb()==original.GetPixel(50,20).ToArgb()&&result.GetPixel(10,12).R==127,"元に戻すで直近のぼかしだけを解除");
            }
            using(var original=White(64,40)) {
                using(var g=Graphics.FromImage(original)) {g.Clear(Color.Black);g.FillRectangle(Brushes.White,30,0,4,40);}
                var weak=new AnnotationDocument();weak.Add(Effect(DrawingTool.Blur,2,new PointF(0,0),new PointF(64,40)));
                var strong=new AnnotationDocument();strong.Add(Effect(DrawingTool.Blur,20,new PointF(0,0),new PointF(64,40)));
                using(var low=weak.Render(original))using(var high=strong.Render(original))
                    Check(low.GetPixel(31,20).R>high.GetPixel(31,20).R,"ぼかしは強度を上げると広い範囲で平滑化");
                var model=new AnnotationDocument();
                model.Add(new DrawingMark(DrawingTool.Pen,Color.Red,6,new[]{new PointF(18,18)}));
                model.Add(Effect(DrawingTool.Mosaic,16,new PointF(8,8),new PointF(24,24)));
                using(var covered=model.Render(original))
                    Check(covered.GetPixel(18,18).R<200&&covered.GetPixel(18,18).ToArgb()==covered.GetPixel(8,8).ToArgb(),"先に追加した描画にもモザイクを適用");
                model.Add(new DrawingMark(DrawingTool.Pen,Color.Blue,4,new[]{new PointF(18,18)}));
                using(var result=model.Render(original))Check(result.GetPixel(18,18).B==255,"モザイクの後に描いた線を上に表示");
            }
            using(var original=White(32,24)) {
                using(var g=Graphics.FromImage(original)) {g.Clear(Color.Black);g.FillRectangle(Brushes.White,0,8,32,4);}
                var model=new AnnotationDocument();model.Add(Effect(DrawingTool.Blur,5,new PointF(4,4),new PointF(28,20)));
                using(var result=model.Render(original))
                    Check(Gray(result.GetPixel(16,9))&&Gray(result.GetPixel(16,14))&&result.GetPixel(3,9).R==255,"縦方向もぼかし、隣接する範囲外の画素を維持");
            }
        }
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
                TestPixelEffects();
                TestCrop();
                TestPreviewGestures();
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
                Check(PreviewForm.ToImagePoint(new Point(900,900),rect,new Size(800,400),true)==new PointF(800,400),"加工の範囲は画像の最終ピクセルまで含む");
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
                    Check(editor.Text=="Edit image"&&toolbar.Items["ToolPen"].Text=="Brush"&&toolbar.Items["ClearDrawing"].Text=="Clear edits"&&toolbar.BackColor==Theme.Surface,"編集ボタンと描画ツールが英語・ダークモードに追従");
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
                L.SetLanguage("ja");Theme.SetDark(false);
                using(var main=new MainForm(options)) {
                    main.Show();main.RememberCapture(Stripes(800,480),null,DateTime.Now);var entry=((CaptureHistory)Field(main,"history")).Items[0];
                    FindButton(main,"プレビューを開く").PerformClick();Application.DoEvents();var preview=(PreviewForm)Field(main,"preview");
                    ((Button)Field(preview,"editButton")).PerformClick();Tool(preview,DrawingTool.Mosaic);
                    var strength=(TrackBar)Field(preview,"effectStrength");var toolbar=(ToolStrip)Field(preview,"drawingBar");
                    Check(((ToolStripControlHost)Field(preview,"effectStrengthHost")).Available&&strength.Minimum==2&&strength.Maximum==40&&!toolbar.Items["DrawingColor"].Available,"モザイク選択時に強度スライダーを表示");
                    strength.Value=16;
                    Drag(preview,DrawingTool.Mosaic,new PointF(40,40),new PointF(240,180));
                    var image=(Bitmap)Field(preview,"image");Check(entry.Drawings.Count==1&&Gray(image.GetPixel(100,100))&&image.GetPixel(300,100).ToArgb()==entry.Image.GetPixel(300,100).ToArgb(),"拡大縮小表示でドラッグした範囲にモザイクを反映");
                    strength.Value=22;Drag(preview,DrawingTool.Blur,new PointF(320,180),new PointF(550,330));
                    Check(entry.Drawings.Count==2&&entry.Drawings.Snapshot()[0].EffectStrength==16&&entry.Drawings.Snapshot()[1].EffectStrength==22&&Gray(((Bitmap)Field(preview,"image")).GetPixel(420,240)),"複数箇所で加工強度を個別に保持");
                    string path=Path.Combine(root,"mosaic-blur.png");preview.SaveTo(path,"PNG");
                    using(var saved=new Bitmap(path))Check(saved.Size==entry.Image.Size&&Gray(saved.GetPixel(100,100))&&Gray(saved.GetPixel(420,240))&&entry.IsSaved,"保存画像に両方の加工を反映");
                    using(var expected=entry.Drawings.Render(entry.Image)) {
                        var thumb=entry.Thumbnail();using(var scaled=new Bitmap(thumb.Width,thumb.Height)) {
                            using(var graphics=Graphics.FromImage(scaled)) {graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;graphics.DrawImage(expected,new Rectangle(Point.Empty,thumb.Size));}
                            Check(thumb.GetPixel(20,20).ToArgb()==scaled.GetPixel(20,20).ToArgb()&&thumb.GetPixel(85,48).ToArgb()==scaled.GetPixel(85,48).ToArgb(),"メインのサムネイルにもモザイクとぼかしを反映");
                        }
                    }
                    Shot(preview,"effects-ja-light");
                    L.SetLanguage("en");Theme.SetDark(true);Application.DoEvents();
                    Check(toolbar.Items["ToolMosaic"].Text=="Mosaic"&&toolbar.Items["ToolBlur"].Text=="Blur"&&strength.AccessibleName=="Effect strength (px)"&&((ToolStripLabel)Field(preview,"effectStrengthLabel")).Text=="Strength 22 px","英語表示と強度の数値表示");
                    Shot(preview,"effects-en-dark");
                    toolbar.Items["UndoDrawing"].PerformClick();Check(entry.Drawings.Count==1&&!entry.IsSaved&&((Bitmap)Field(preview,"image")).GetPixel(420,240).ToArgb()==entry.Image.GetPixel(420,240).ToArgb(),"加工後の元に戻すと保存済み状態を更新");
                    preview.Close();FindButton(main,"Open preview").PerformClick();preview=(PreviewForm)Field(main,"preview");Check(Gray(((Bitmap)Field(preview,"image")).GetPixel(100,100)),"プレビューの再表示でも加工済み画像を保持");
                    ((Button)Field(preview,"editButton")).PerformClick();
                    ((Button)Field(preview,"zoom")).PerformClick();
                    Tool(preview,DrawingTool.Crop);toolbar=(ToolStrip)Field(preview,"drawingBar");
                    Check(toolbar.Items["ToolCrop"].Text=="Crop"&&!toolbar.Items["DrawingColor"].Available&&!((ToolStripControlHost)Field(preview,"effectStrengthHost")).Available,"英語・ダークモードのトリミングツールと専用表示");
                    Mouse(preview,"DrawingMouseDown",Position(preview,new PointF(40,40)));
                    Mouse(preview,"DrawingMouseMove",Position(preview,new PointF(360,240)));
                    Shot(preview,"crop-selection-en-dark");
                    Mouse(preview,"DrawingMouseUp",Position(preview,new PointF(360,240)));Application.DoEvents();
                    Check(((Bitmap)Field(preview,"image")).Size==new Size(320,200)&&entry.Image.Size==new Size(800,480)&&!entry.IsSaved,"実寸表示のトリミングで画像寸法を変更し、元画像は保持");
                    Check(entry.ToString().Contains("320 × 200")&&entry.Thumbnail().Size==AspectResize.Fit(new Size(320,200),new Size(163,105)),"履歴の寸法とサムネイルを切り出し後に更新");
                    Drag(preview,DrawingTool.Pen,new PointF(20,20),new PointF(80,40));
                    string cropPath=Path.Combine(root,"cropped.png");preview.SaveTo(cropPath,"PNG");
                    using(var saved=new Bitmap(cropPath))Check(saved.Size==new Size(320,200)&&Gray(saved.GetPixel(60,60))&&Red(saved,50,30)&&entry.IsSaved,"保存画像にトリミング・モザイク・追加描画を反映");
                    preview.Close();FindButton(main,"Open preview").PerformClick();preview=(PreviewForm)Field(main,"preview");
                    Check(((Bitmap)Field(preview,"image")).Size==new Size(320,200),"再表示してもトリミングを保持");
                    ((Button)Field(preview,"editButton")).PerformClick();toolbar=(ToolStrip)Field(preview,"drawingBar");
                    toolbar.Items["UndoDrawing"].PerformClick();toolbar.Items["UndoDrawing"].PerformClick();
                    Check(((Bitmap)Field(preview,"image")).Size==new Size(800,480)&&Gray(((Bitmap)Field(preview,"image")).GetPixel(100,100)),"トリミングの元に戻すで元の寸法と先行加工を復元");
                    L.SetLanguage("ja");Theme.SetDark(false);Application.DoEvents();
                    Tool(preview,DrawingTool.Crop);int beforeCrop=entry.Drawings.Count;
                    Drag(preview,DrawingTool.Crop,new PointF(50,50),new PointF(50,50));
                    Check(entry.Drawings.Count==beforeCrop&&toolbar.Items["ToolCrop"].Text=="トリミング","日本語表示とクリックだけではトリミングしないことを確認");
                    Drag(preview,DrawingTool.Crop,new PointF(0,0),new PointF(800,480));
                    Check(entry.Drawings.Count==beforeCrop,"画像全体のトリミングは変更なし");
                    Drag(preview,DrawingTool.Crop,new PointF(440,300),new PointF(80,80));
                    var croppedSize=((Bitmap)Field(preview,"image")).Size;
                    Check(Math.Abs(croppedSize.Width-360)<=2&&Math.Abs(croppedSize.Height-220)<=2,"縮小表示でも逆方向のドラッグで指定範囲を切り出す");
                    Shot(preview,"crop-result-ja-light");
                    main.Close();
                }
                L.SetLanguage("ja");Theme.SetDark(false);Console.WriteLine("PASS count: "+passed);return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
        }
    }
}
