using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ToruSnap {
    internal static class OcrEngine {
        const string Tesseract="tesseract55.dll", Leptonica="leptonica-1.87.0.dll";

        internal static string Read(Bitmap image,string language) {
            if(language!="jpn"&&language!="eng")throw new ArgumentException("language");
            var folder=Path.Combine(Path.GetTempPath(),"ToruSnap-Ocr-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            IntPtr module=IntPtr.Zero;
            try {
                foreach(string file in new[]{Leptonica,Tesseract}) {
                    using(var input=Resource(file))
                    using(var output=new FileStream(Path.Combine(folder,file),FileMode.CreateNew,FileAccess.Write))
                        input.CopyTo(output);
                }
                // Resolve native dependencies beside the bundled DLL and in System32 only.
                module=LoadLibraryEx(Path.Combine(folder,Tesseract),IntPtr.Zero,0x100|0x800);
                if(module==IntPtr.Zero)throw new InvalidOperationException(L.T("OCRを起動できません。Microsoft Visual C++ 再頒布可能パッケージ（x64）を確認してください。"));
                byte[] model;
                using(var input=Resource(language+".traineddata"))using(var data=new MemoryStream()) {
                    input.CopyTo(data);model=data.ToArray();
                }
                return Recognize(module,image,model,language);
            }finally {
                if(module!=IntPtr.Zero)FreeLibrary(module);
                try {
                    File.Delete(Path.Combine(folder,Tesseract));
                    File.Delete(Path.Combine(folder,Leptonica));
                    Directory.Delete(folder);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }

        static Stream Resource(string name) {
            var stream=typeof(OcrEngine).Assembly.GetManifestResourceStream("ToruSnap.Ocr."+name);
            if(stream==null)throw new InvalidOperationException(L.T("OCRの同梱ファイルが見つかりません。"));
            return stream;
        }

        static string Recognize(IntPtr module,Bitmap image,byte[] model,string language) {
            var create=Export<Create>(module,"TessBaseAPICreate");
            var delete=Export<Delete>(module,"TessBaseAPIDelete");
            var init=Export<Init>(module,"TessBaseAPIInit5");
            var setImage=Export<SetImage>(module,"TessBaseAPISetImage");
            var setPageMode=Export<SetPageMode>(module,"TessBaseAPISetPageSegMode");
            var recognize=Export<RecognizeText>(module,"TessBaseAPIGetUTF8Text");
            var freeText=Export<Delete>(module,"TessDeleteText");
            IntPtr handle=create();
            if(handle==IntPtr.Zero)throw new InvalidOperationException(L.T("OCRを初期化できませんでした。"));
            try {
                // Load the trained data from memory so Windows user names and paths can use any script.
                var pinnedModel=GCHandle.Alloc(model,GCHandleType.Pinned);
                try {
                    if(init(handle,pinnedModel.AddrOfPinnedObject(),model.Length,language,1,IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero,UIntPtr.Zero,0)!=0)
                        throw new InvalidOperationException(L.T("OCRを初期化できませんでした。"));
                }finally {pinnedModel.Free();}

                byte[] pixels=Grayscale(image);
                var pinnedPixels=GCHandle.Alloc(pixels,GCHandleType.Pinned);
                try {
                    setPageMode(handle,3); // Automatic page segmentation.
                    setImage(handle,pinnedPixels.AddrOfPinnedObject(),image.Width,image.Height,1,image.Width);
                    var value=recognize(handle);
                    if(value==IntPtr.Zero)throw new InvalidOperationException(L.T("文字を読み取れませんでした。"));
                    try {
                        int length=0;
                        while(Marshal.ReadByte(value,length)!=0)length++;
                        var utf8=new byte[length];Marshal.Copy(value,utf8,0,length);
                        return Encoding.UTF8.GetString(utf8).Trim().Replace("\r\n","\n").Replace("\n",Environment.NewLine);
                    }finally {freeText(value);}
                }finally {pinnedPixels.Free();}
            }finally {delete(handle);}
        }

        static byte[] Grayscale(Bitmap image) {
            var pixels=new byte[checked(image.Width*image.Height)];
            using(var rgb=new Bitmap(image.Width,image.Height,PixelFormat.Format24bppRgb)) {
                using(var g=Graphics.FromImage(rgb)) {g.Clear(Color.White);g.DrawImageUnscaled(image,0,0);}
                var data=rgb.LockBits(new Rectangle(Point.Empty,rgb.Size),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
                try {
                    var row=new byte[image.Width*3];
                    for(int y=0;y<image.Height;y++) {
                        Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                        for(int x=0,i=0;x<image.Width;x++,i+=3)
                            pixels[y*image.Width+x]=(byte)((29*row[i]+150*row[i+1]+77*row[i+2]+128)>>8);
                    }
                }finally {rgb.UnlockBits(data);}
            }
            return pixels;
        }

        static T Export<T>(IntPtr module,string name) where T:class {
            var address=GetProcAddress(module,name);
            if(address==IntPtr.Zero)throw new InvalidOperationException(L.T("OCRを初期化できませんでした。"));
            return (T)(object)Marshal.GetDelegateForFunctionPointer(address,typeof(T));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr Create();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Delete(IntPtr handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Init(IntPtr handle,IntPtr model,int size,string language,int mode,IntPtr configs,int configCount,IntPtr variableNames,IntPtr variableValues,UIntPtr variableCount,int onlyNonDebug);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void SetImage(IntPtr handle,IntPtr pixels,int width,int height,int bytesPerPixel,int stride);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void SetPageMode(IntPtr handle,int mode);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr RecognizeText(IntPtr handle);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string path,IntPtr reserved,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
    }
}
