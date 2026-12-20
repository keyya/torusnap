using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ToruSnap {
    // Freeze the pointer before opening the selection overlay, including its native size and hotspot.
    internal sealed class CursorSnapshot : IDisposable {
        IntPtr handle;
        readonly Point topLeft;
        readonly Size size;
        CursorSnapshot(IntPtr handle,Point topLeft,Size size) {this.handle=handle;this.topLeft=topLeft;this.size=size;}
        internal static CursorSnapshot Capture() {
            var info=new CURSORINFO {cbSize=Marshal.SizeOf(typeof(CURSORINFO))};
            if(!GetCursorInfo(ref info))throw new Win32Exception(Marshal.GetLastWin32Error());
            if((info.flags&1)==0||(info.flags&2)!=0||info.hCursor==IntPtr.Zero)return null;
            return FromHandle(info.hCursor,info.position);
        }
        internal static CursorSnapshot FromHandle(IntPtr cursor,Point position) {
            IntPtr copy=CopyIcon(cursor);if(copy==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            var info=new ICONINFO();
            try {
                if(!GetIconInfo(copy,out info))throw new Win32Exception(Marshal.GetLastWin32Error());
                BITMAP bitmap;
                if(GetObject(info.color!=IntPtr.Zero?info.color:info.mask,Marshal.SizeOf(typeof(BITMAP)),out bitmap)==0)throw new Win32Exception(Marshal.GetLastWin32Error());
                int height=info.color!=IntPtr.Zero?bitmap.height:bitmap.height/2;
                if(bitmap.width<=0||height<=0)throw new InvalidOperationException(L.T("マウスカーソルを取得できませんでした。"));
                var snapshot=new CursorSnapshot(copy,new Point(position.X-(int)info.hotX,position.Y-(int)info.hotY),new Size(bitmap.width,height));copy=IntPtr.Zero;return snapshot;
            }finally {
                if(info.mask!=IntPtr.Zero)DeleteObject(info.mask);if(info.color!=IntPtr.Zero)DeleteObject(info.color);
                if(copy!=IntPtr.Zero)DestroyIcon(copy);
            }
        }
        internal void Draw(Bitmap image,Point screenOrigin) {
            if(handle==IntPtr.Zero)throw new ObjectDisposedException("CursorSnapshot");
            var cursorBounds=new Rectangle(topLeft.X-screenOrigin.X,topLeft.Y-screenOrigin.Y,size.Width,size.Height);
            var clip=Rectangle.Intersect(new Rectangle(Point.Empty,image.Size),cursorBounds);if(clip.Width<=0||clip.Height<=0)return;
            // Seed a native bitmap with the captured background for AND/XOR cursors.
            // Graphics.GetHdc can use a temporary surface without that background;
            // a separate RGB patch also preserves the screenshot's opaque alpha.
            using(var patch=new Bitmap(clip.Width,clip.Height,PixelFormat.Format24bppRgb)) {
                using(var g=Graphics.FromImage(patch))g.DrawImage(image,new Rectangle(Point.Empty,clip.Size),clip,GraphicsUnit.Pixel);
                IntPtr bitmap=IntPtr.Zero,dc=IntPtr.Zero,previous=IntPtr.Zero;
                try {
                    bitmap=patch.GetHbitmap();dc=CreateCompatibleDC(IntPtr.Zero);
                    if(dc==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
                    previous=SelectObject(dc,bitmap);
                    if(previous==IntPtr.Zero||previous==new IntPtr(-1))throw new Win32Exception(Marshal.GetLastWin32Error());
                    if(!DrawIconEx(dc,cursorBounds.X-clip.X,cursorBounds.Y-clip.Y,handle,size.Width,size.Height,0,IntPtr.Zero,3))throw new Win32Exception(Marshal.GetLastWin32Error());
                    using(var completed=Image.FromHbitmap(bitmap))using(var g=Graphics.FromImage(image))g.DrawImageUnscaled(completed,clip.Location);
                }finally {
                    if(dc!=IntPtr.Zero) {if(previous!=IntPtr.Zero&&previous!=new IntPtr(-1))SelectObject(dc,previous);DeleteDC(dc);}
                    if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
                }
            }
        }
        public void Dispose() {if(handle!=IntPtr.Zero) {DestroyIcon(handle);handle=IntPtr.Zero;}}

        [StructLayout(LayoutKind.Sequential)] struct CURSORINFO {internal int cbSize,flags;internal IntPtr hCursor;internal Point position;}
        [StructLayout(LayoutKind.Sequential)] struct ICONINFO {[MarshalAs(UnmanagedType.Bool)]internal bool icon;internal uint hotX,hotY;internal IntPtr mask,color;}
        [StructLayout(LayoutKind.Sequential)] struct BITMAP {internal int type,width,height,widthBytes;internal ushort planes,bitsPixel;internal IntPtr bits;}
        [DllImport("user32.dll",SetLastError=true)]static extern bool GetCursorInfo(ref CURSORINFO info);
        [DllImport("user32.dll",SetLastError=true)]static extern IntPtr CopyIcon(IntPtr icon);
        [DllImport("user32.dll",SetLastError=true)]static extern bool GetIconInfo(IntPtr icon,out ICONINFO info);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
        [DllImport("gdi32.dll",EntryPoint="GetObjectW",SetLastError=true)]static extern int GetObject(IntPtr handle,int size,out BITMAP bitmap);
        [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr handle);
        [DllImport("gdi32.dll",SetLastError=true)]static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll",SetLastError=true)]static extern IntPtr SelectObject(IntPtr dc,IntPtr value);
        [DllImport("user32.dll",SetLastError=true)]static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr icon,int width,int height,uint step,IntPtr brush,uint flags);
    }
}
