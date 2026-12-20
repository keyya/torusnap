using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace ToruSnap {
    internal static class ImageWriter {
        internal static string DialogFilter {get {return L.T("PNG 画像|*.png|JPEG 画像|*.jpg|WebP 画像|*.webp");}}
        internal static string Extension(string format) {return format=="WebP"?".webp":format=="JPEG"?".jpg":".png";}
        internal static int FilterIndex(string filename) {string ext=Path.GetExtension(filename).ToLowerInvariant();return ext==".webp"?3:ext==".jpg"||ext==".jpeg"?2:1;}
        internal static string FilterFormat(int index) {return index==3?"WebP":index==2?"JPEG":"PNG";}
        internal static string AvailableSavePath(string directory,string filename) {
            string stem=Path.GetFileNameWithoutExtension(filename),extension=Path.GetExtension(filename);
            for(int suffix=0;;suffix++) {
                string candidate=Path.Combine(directory,stem+(suffix==0?"":"_"+suffix.ToString(System.Globalization.CultureInfo.InvariantCulture))+extension);
                if(!File.Exists(candidate)&&!Directory.Exists(candidate))return candidate;
            }
        }
        internal static void Write(Bitmap image,Stream destination,string format,int quality=100) {
            quality=Math.Max(1,Math.Min(100,quality));
            if(format=="WebP") {WriteWebP(image,destination,quality);return;}
            if(format=="JPEG") {
                var encoder=Array.Find(ImageCodecInfo.GetImageEncoders(),delegate(ImageCodecInfo codec) {return codec.FormatID==ImageFormat.Jpeg.Guid;});
                using(var parameters=new EncoderParameters(1)) {
                    parameters.Param[0]=new EncoderParameter(Encoder.Quality,(long)quality);
                    image.Save(destination,encoder,parameters);
                }
                return;
            }
            image.Save(destination,ImageFormat.Png);
        }
        static void WriteWebP(Bitmap image,Stream destination,int quality) {
            string directory=Path.Combine(Path.GetTempPath(),"ToruSnap-WebP-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string encoder=Path.Combine(directory,"cwebp.exe"),input=Path.Combine(directory,"input.png"),output=Path.Combine(directory,"output.webp");
            try {
                using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("ToruSnap.cwebp.exe")) {
                    if(resource==null)throw new InvalidOperationException(L.T("WebPエンコーダーが含まれていません。正式なビルドを使用してください。"));
                    using(var file=File.Create(encoder))resource.CopyTo(file);
                }
                image.Save(input,ImageFormat.Png);
                string options=quality==100?"-lossless -exact -m 4 -q 50":"-m 4 -alpha_q 100 -q "+quality.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var start=new ProcessStartInfo(encoder,"-quiet "+options+" input.png -o output.webp") {WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardError=true};
                using(var process=Process.Start(start)) {
                    var error=process.StandardError.ReadToEndAsync();
                    if(!process.WaitForExit(60000)) {process.Kill();process.WaitForExit();throw new InvalidOperationException(L.T("WebPの変換がタイムアウトしました。"));}
                    if(process.ExitCode!=0)throw new InvalidOperationException(L.T("WebPに変換できませんでした。\n")+error.GetAwaiter().GetResult());
                }
                using(var encoded=File.OpenRead(output))encoded.CopyTo(destination);
            }finally {
                foreach(string path in new[]{input,output,encoder})try {File.Delete(path);}catch(IOException) {}catch(UnauthorizedAccessException) {}
                try {Directory.Delete(directory);}catch(IOException) {}catch(UnauthorizedAccessException) {}
            }
        }
        internal static void SaveAs(Bitmap image,string path,string format,int quality=100) {
            // Encode before opening an existing destination, so conversion failures cannot truncate it.
            using(var encoded=new MemoryStream()) {
                Write(image,encoded,format,quality);encoded.Position=0;
                using(var file=new FileStream(path,FileMode.Create,FileAccess.Write))encoded.CopyTo(file);
            }
        }
    }
}
