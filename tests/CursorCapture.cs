using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class CursorCaptureTest {
        const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        static int passed;
        static readonly Color PointerColor=Color.FromArgb(255,240,40,180);
        [StructLayout(LayoutKind.Sequential)]struct ICONINFO {[MarshalAs(UnmanagedType.Bool)]internal bool icon;internal uint hotX,hotY;internal IntPtr mask,color;}
        [DllImport("gdi32.dll")]static extern IntPtr CreateBitmap(int width,int height,uint planes,uint bits,byte[] pixels);
        [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr handle);
        [DllImport("user32.dll")]static extern IntPtr CreateIconIndirect(ref ICONINFO info);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
        [DllImport("user32.dll")]static extern uint GetGuiResources(IntPtr process,uint flag);
        [DllImport("user32.dll")]static extern uint GetClipboardSequenceNumber();
        static object Field(object value,string name) {return value.GetType().GetField(name,Private).GetValue(value);}
        static void Set(object value,string name,object next) {value.GetType().GetField(name,Private).SetValue(value,next);}
        static object Invoke(object value,string name,params object[] args) {return value.GetType().GetMethod(name,Private).Invoke(value,args);}
        static void Check(bool value,string text) {if(!value)throw new Exception(text);passed++;Console.WriteLine("PASS: "+text);}
        static Bitmap Background() {var image=new Bitmap(100,80,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(image))g.Clear(Color.White);return image;}
        static bool Pointer(Bitmap image,int x,int y) {return image.GetPixel(x,y).ToArgb()==PointerColor.ToArgb();}
        static IntPtr TestCursor(bool mono) {
            IntPtr mask=IntPtr.Zero,color=IntPtr.Zero;
            try {
                if(mono) {
                    var pixels=new byte[16*2*2];for(int i=0;i<32;i++)pixels[i]=255;
                    // Upper AND mask is white; lower XOR mask inverts the left 8 pixels.
                    for(int y=0;y<8;y++)pixels[32+y*2]=255;
                    mask=CreateBitmap(16,32,1,1,pixels);
                }else {
                    var pixels=new byte[16*16*4];for(int i=0;i<pixels.Length;i+=4) {pixels[i]=PointerColor.B;pixels[i+1]=PointerColor.G;pixels[i+2]=PointerColor.R;pixels[i+3]=255;}
                    color=CreateBitmap(16,16,1,32,pixels);mask=CreateBitmap(16,16,1,1,new byte[32]);
                }
                var info=new ICONINFO {icon=false,hotX=3,hotY=5,mask=mask,color=color};var result=CreateIconIndirect(ref info);
                if(result==IntPtr.Zero)throw new Exception("test cursor creation failed");return result;
            }finally {if(mask!=IntPtr.Zero)DeleteObject(mask);if(color!=IntPtr.Zero)DeleteObject(color);}
        }
        static void Shot(Form form,string name) {Application.DoEvents();using(var image=new Bitmap(form.Width,form.Height)) {form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));}}
        static void SaveSetting(Settings value,bool on,bool save,string screenshot) {
            using(var form=new SettingsForm(value)) {
                form.Show();Application.DoEvents();var box=(CheckBox)Field(form,"includeCursor");box.Checked=on;
                if(screenshot!=null) {var tab=box.Parent as TabPage;if(tab!=null)tab.ScrollControlIntoView(box);Shot(form,screenshot);}
                if(save)Invoke(form,"Save",null,EventArgs.Empty);else form.Close();
                Application.DoEvents();
            }
        }
        static CaptureEntry Shoot(MainForm main,Form target,int kind,Point pointer,bool exclude,bool cancel) {
            Exception failure=null;bool opened=false;Rectangle selected=Rectangle.Empty;Rectangle screen=SystemInformation.VirtualScreen;
            target.Activate();Cursor.Position=pointer;Application.DoEvents();Cursor.Current=target.Cursor;
            if(Cursor.Position!=pointer)throw new InvalidOperationException("テスト用カーソルを移動できません。Windowsデスクトップを操作できる環境で実行してください。");
            using(var timer=new Timer {Interval=30}) {
                timer.Tick+=delegate {
                    CaptureOverlay overlay=null;foreach(Form form in Application.OpenForms)if(form is CaptureOverlay) {overlay=(CaptureOverlay)form;break;}
                    if(overlay==null)return;timer.Stop();opened=true;
                    try {
                        if(cancel) {overlay.DialogResult=DialogResult.Cancel;overlay.Close();return;}
                        var local=new Point(pointer.X-screen.X,pointer.Y-screen.Y);
                        if(kind==2)Invoke(overlay,"Pick",local);
                        else {
                            selected=exclude?new Rectangle(target.Left-screen.X+24,target.Top-screen.Y+50,60,40):new Rectangle(local.X-30,local.Y-30,100,80);
                            Set(overlay,"selection",selected);
                        }
                        selected=(Rectangle)Field(overlay,"selection");
                        // Selection-time pointer movement must not change the frozen cursor image/position.
                        Cursor.Position=new Point(screen.Right-10,screen.Bottom-10);Cursor.Current=Cursors.Cross;
                        Invoke(overlay,"Confirm");
                    }catch(Exception ex) {failure=ex;overlay.Close();}
                };
                if(kind!=1)timer.Start();
                var task=(Task)Invoke(main,"Take",kind);var clock=System.Diagnostics.Stopwatch.StartNew();
                while(!task.IsCompleted) {Application.DoEvents();System.Threading.Thread.Sleep(5);if(clock.ElapsedMilliseconds>10000)throw new TimeoutException("capture");}
                task.GetAwaiter().GetResult();timer.Stop();
            }
            if(failure!=null)throw failure;if(kind!=1&&!opened)throw new Exception("selection screen did not open");
            if(cancel)return null;
            var entry=(CaptureEntry)Field(main,"selectedCapture");
            int x=pointer.X-screen.X-3-(kind==1?0:selected.X),y=pointer.Y-screen.Y-5-(kind==1?0:selected.Y);
            bool expected=((Settings)Field(main,"settings")).IncludeCursor&&!exclude;
            if(expected)Check(Pointer(entry.Image,x+2,y+2),(kind==1?"全画面":kind==2?"ウィンドウ":"範囲選択")+"撮影に選択前のカーソルを正しい位置で反映");
            else if(!exclude)Check(!Pointer(entry.Image,x+2,y+2),"設定オフではカーソルを画像に含めない");
            else {bool found=false;for(int yy=0;yy<entry.Image.Height;yy++)for(int xx=0;xx<entry.Image.Width;xx++)found|=Pointer(entry.Image,xx,yy);Check(!found,"選択範囲外のカーソルは画像に含めない");}
            return entry;
        }
        [STAThread]static int Main() {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);int result=1;
            using(var timer=new Timer {Interval=10}) {timer.Tick+=delegate {timer.Stop();result=Run();Application.ExitThread();};timer.Start();Application.Run();}return result;
        }
        static int Run() {
            IntPtr native=IntPtr.Zero,mono=IntPtr.Zero;Point originalPointer=Cursor.Position;uint clipboard=GetClipboardSequenceNumber();
            try {
                string root=AppDomain.CurrentDomain.BaseDirectory;File.WriteAllText(Path.Combine(root,"portable.txt"),"test");L.SetLanguage("ja");
                Check(!Settings.Defaults().IncludeCursor,"初期設定はカーソル撮影オフ");
                File.WriteAllText(Settings.FilePath,"{\"AutoSave\":false,\"Copy\":false,\"ShowPreview\":false}");
                Check(!Settings.Load(Settings.FilePath).IncludeCursor,"旧設定もカーソル撮影オフで移行");
                var options=Settings.Defaults();options.AutoSave=false;options.Copy=false;options.ShowPreview=false;options.Hotkeys=false;options.Tray=false;options.Save(Settings.FilePath);
                SaveSetting(options,true,true,"cursor-settings-ja");Check(options.IncludeCursor&&Settings.Load(Settings.FilePath).IncludeCursor,"設定画面でオンを保存し、その場と再起動後に反映");
                string before=File.ReadAllText(Settings.FilePath);SaveSetting(options,false,false,null);Check(options.IncludeCursor&&File.ReadAllText(Settings.FilePath)==before,"変更をキャンセルすると設定とファイルを維持");
                L.SetLanguage("en");Theme.SetDark(true);options.DarkMode=true;
                using(var form=new SettingsForm(options)) {form.Show();var box=(CheckBox)Field(form,"includeCursor");Check(box.Text=="Include mouse cursor in captures"&&box.Checked&&box.ForeColor==Theme.Ink,"英語とダークモードに対応した設定表示");((TabPage)box.Parent).ScrollControlIntoView(box);Shot(form,"cursor-settings-en-dark");form.Close();}
                L.SetLanguage("ja");options.DarkMode=false;Theme.SetDark(false);SaveSetting(options,false,true,null);Check(!options.IncludeCursor&&!Settings.Load(Settings.FilePath).IncludeCursor,"設定画面でオフも保存・再読込可能");
                native=TestCursor(false);mono=TestCursor(true);
                using(var snapshot=CursorSnapshot.FromHandle(native,new Point(128,252)))using(var image=Background()) {
                    snapshot.Draw(image,new Point(100,200));
                    Check(Pointer(image,25,47)&&Pointer(image,40,62)&&image.GetPixel(24,47).ToArgb()==Color.White.ToArgb(),"カーソルのホットスポットと撮影原点を補正");
                    Check(image.GetPixel(25,47).A==255,"カーソル合成後も不透明度を維持");
                    string png=Path.Combine(root,"cursor.png");ImageWriter.SaveAs(image,png,"PNG");using(var decoded=new Bitmap(png))Check(Pointer(decoded,25,47)&&decoded.GetPixel(25,47).A==255,"PNG保存後もカーソルの色と不透明度を保持");
                }
                using(var snapshot=CursorSnapshot.FromHandle(native,new Point(-1880,-160)))using(var image=Background()) {snapshot.Draw(image,new Point(-1920,-200));Check(Pointer(image,37,35),"負座標のモニターでもカーソル位置を補正");}
                using(var snapshot=CursorSnapshot.FromHandle(native,new Point(1,2)))using(var image=Background()) {snapshot.Draw(image,Point.Empty);Check(Pointer(image,0,0)&&Pointer(image,13,12)&&image.GetPixel(14,13).G==255,"左上の画像境界ではカーソルを正しく切り取る");}
                using(var snapshot=CursorSnapshot.FromHandle(native,new Point(101,83)))using(var image=Background()) {snapshot.Draw(image,Point.Empty);Check(Pointer(image,99,79)&&image.GetPixel(97,77).G==255,"右下の画像境界でもはみ出す部分を切り取る");}
                using(var snapshot=CursorSnapshot.FromHandle(native,new Point(103,5)))using(var image=Background()) {snapshot.Draw(image,Point.Empty);Check(image.GetPixel(99,0).G==255,"画像の外側に接するカーソルでも例外や不要な描画がない");}
                using(var snapshot=CursorSnapshot.FromHandle(mono,new Point(23,25)))using(var image=Background()) {
                    using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(20,40,60));snapshot.Draw(image,Point.Empty);
                    var pixel=image.GetPixel(22,22);Check(pixel.R==235&&pixel.G==215&&pixel.B==195&&pixel.A==255&&image.GetPixel(30,30).R==20,"モノクロの反転カーソルも背景色に合わせて合成");
                }
                uint resources=GetGuiResources(System.Diagnostics.Process.GetCurrentProcess().Handle,0);
                for(int i=0;i<200;i++)using(var snapshot=CursorSnapshot.FromHandle(native,new Point(30,30)))using(var image=Background())snapshot.Draw(image,Point.Empty);
                Check(GetGuiResources(System.Diagnostics.Process.GetCurrentProcess().Handle,0)<=resources+2,"繰り返し撮影後もカーソルとGDIビットマップのハンドルを解放");
                using(var borrowed=new Cursor(native))using(var target=new Form {Text="ToruSnap cursor test",StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(80,80,480,320),BackColor=Color.White,Cursor=borrowed,TopMost=true})using(var main=new MainForm(options)) {
                    target.Show();main.Show();Application.DoEvents();Point pointer=target.PointToScreen(new Point(240,160));
                    Shoot(main,target,1,pointer,false,false);
                    options.IncludeCursor=true;options.ShowPreview=true;options.AutoSave=true;
                    var full=Shoot(main,target,1,pointer,false,false);var screen=SystemInformation.VirtualScreen;
                    using(var image=new Bitmap(full.SavedPath))Check(Pointer(image,pointer.X-screen.X-1,pointer.Y-screen.Y-3),"自動保存にもカーソルを含める");
                    var preview=(PreviewForm)Field(main,"preview");Check(Pointer((Bitmap)Field(preview,"image"),pointer.X-screen.X-1,pointer.Y-screen.Y-3),"プレビューにもカーソル入り画像を表示");
                    options.ShowPreview=false;options.AutoSave=false;
                    Shoot(main,target,0,pointer,false,false);Shoot(main,target,2,pointer,false,false);Shoot(main,target,0,pointer,true,false);
                    int count=((CaptureHistory)Field(main,"history")).Items.Count;Shoot(main,target,0,pointer,false,true);Check(((CaptureHistory)Field(main,"history")).Items.Count==count,"選択キャンセルでは履歴へ画像を追加しない");
                    target.Activate();Cursor.Position=pointer;Application.DoEvents();Cursor.Current=borrowed;
                    Cursor.Hide();try {using(var hidden=CursorSnapshot.Capture())Check(hidden==null,"非表示のカーソルは取り込まない");}finally {Cursor.Show();}
                    main.Close();target.Close();
                }
                IntPtr temporary=TestCursor(false);CursorSnapshot independent;
                try {independent=CursorSnapshot.FromHandle(temporary,new Point(30,30));}finally {DestroyIcon(temporary);}
                using(independent)using(var image=Background()) {independent.Draw(image,Point.Empty);Check(Pointer(image,27,25),"取得元のハンドルが消えてもコピーしたカーソルを保持");}
                Check(clipboard==GetClipboardSequenceNumber(),"テスト中に個人のクリップボードを変更しない");
                Console.WriteLine("PASS count: "+passed);return 0;
            }catch(Exception ex) {Console.WriteLine("FAIL: "+ex);return 1;}
            finally {Cursor.Position=originalPointer;if(native!=IntPtr.Zero)DestroyIcon(native);if(mono!=IntPtr.Zero)DestroyIcon(mono);Theme.SetDark(false);L.SetLanguage("ja");}
        }
    }
}
