using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ToruSnap {
    internal static class ImageRegionEffect {
        internal static void Apply(Bitmap bitmap,RectangleF bounds,int strength,DrawingTool tool) {
            var region=Rectangle.Intersect(new Rectangle(Point.Empty,bitmap.Size),
                Rectangle.FromLTRB((int)Math.Floor(bounds.Left),(int)Math.Floor(bounds.Top),
                    (int)Math.Ceiling(bounds.Right),(int)Math.Ceiling(bounds.Bottom)));
            if(region.Width==0||region.Height==0)return;
            int rowBytes=checked(region.Width*4);
            var pixels=new byte[checked(rowBytes*region.Height)];
            var data=bitmap.LockBits(region,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try {
                for(int y=0;y<region.Height;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),pixels,y*rowBytes,rowBytes);
                if(tool==DrawingTool.Mosaic)Mosaic(pixels,region.Width,region.Height,strength);
                else Blur(pixels,region.Width,region.Height,strength);
                for(int y=0;y<region.Height;y++)Marshal.Copy(pixels,y*rowBytes,IntPtr.Add(data.Scan0,y*data.Stride),rowBytes);
            }finally {bitmap.UnlockBits(data);}
        }

        static void Mosaic(byte[] pixels,int width,int height,int blockSize) {
            for(int top=0;top<height;top+=blockSize) {
                int bottom=Math.Min(height,top+blockSize);
                for(int left=0;left<width;left+=blockSize) {
                    int right=Math.Min(width,left+blockSize);
                    int count=(right-left)*(bottom-top);
                    int blue=0,green=0,red=0,alpha=0;
                    for(int y=top;y<bottom;y++) {
                        for(int x=left;x<right;x++) {
                            int i=(y*width+x)*4;
                            blue+=pixels[i];green+=pixels[i+1];red+=pixels[i+2];alpha+=pixels[i+3];
                        }
                    }
                    byte b=(byte)(blue/count),g=(byte)(green/count),r=(byte)(red/count),a=(byte)(alpha/count);
                    for(int y=top;y<bottom;y++) {
                        for(int x=left;x<right;x++) {
                            int i=(y*width+x)*4;
                            pixels[i]=b;pixels[i+1]=g;pixels[i+2]=r;pixels[i+3]=a;
                        }
                    }
                }
            }
        }

        static void Blur(byte[] pixels,int width,int height,int radius) {
            var horizontal=new byte[pixels.Length];
            // Repeating a separable rolling average creates a softer blur without sampling outside the selection.
            for(int pass=0;pass<2;pass++) {
                BlurPass(pixels,horizontal,width,height,width*4,4,radius);
                BlurPass(horizontal,pixels,height,width,4,width*4,radius);
            }
        }

        static void BlurPass(byte[] input,byte[] output,int length,int lines,int lineStep,int pixelStep,int radius) {
            for(int line=0;line<lines;line++) {
                int start=line*lineStep;
                for(int channel=0;channel<4;channel++) {
                    int offset=start+channel;
                    int sum=0,right=Math.Min(length-1,radius);
                    for(int position=0;position<=right;position++)sum+=input[offset+position*pixelStep];
                    int left=0;
                    for(int position=0;position<length;position++) {
                        output[offset+position*pixelStep]=(byte)(sum/(right-left+1));
                        if(position>=radius) {sum-=input[offset+left*pixelStep];left++;}
                        if(right<length-1) {right++;sum+=input[offset+right*pixelStep];}
                    }
                }
            }
        }
    }
}
