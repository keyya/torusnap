using System;
using System.Drawing;

namespace ToruSnap {
    internal static class AspectResize {
        internal static Size Fit(Size image, Size available) {
            double scale=Math.Min(available.Width/(double)image.Width,available.Height/(double)image.Height);
            return AtScale(image,scale);
        }
        static Size AtScale(Size image,double scale) {
            return new Size(Math.Max(1,(int)Math.Round(image.Width*scale)),Math.Max(1,(int)Math.Round(image.Height*scale)));
        }
        internal static Rectangle Constrain(Rectangle proposed,int edge,Rectangle start,Size image,Size chrome,Size minimum,Size maximum) {
            int width=Math.Max(1,proposed.Width-chrome.Width),height=Math.Max(1,proposed.Height-chrome.Height);
            bool widthDriven=edge==1||edge==2;
            if(edge==4||edge==5||edge==7||edge==8)
                widthDriven=Math.Abs(width-(start.Width-chrome.Width))/(double)image.Width>=Math.Abs(height-(start.Height-chrome.Height))/(double)image.Height;
            double scale=widthDriven?width/(double)image.Width:height/(double)image.Height;
            double minScale=Math.Max(minimum.Width/(double)image.Width,minimum.Height/(double)image.Height);
            double maxScale=Math.Min(maximum.Width/(double)image.Width,maximum.Height/(double)image.Height);
            scale=Math.Min(maxScale,Math.Max(minScale,scale));
            Size viewport=AtScale(image,scale);
            int outerWidth=viewport.Width+chrome.Width,outerHeight=viewport.Height+chrome.Height;
            int left=edge==1||edge==4||edge==7?proposed.Right-outerWidth:proposed.Left;
            int top=edge==3||edge==4||edge==5?proposed.Bottom-outerHeight:proposed.Top;
            return new Rectangle(left,top,outerWidth,outerHeight);
        }
    }
}
