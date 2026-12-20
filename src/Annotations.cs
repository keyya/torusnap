using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ToruSnap {
    internal enum DrawingTool { Ellipse, Rectangle, Arrow, Pen, Text }
    // Immutable marks use original image coordinates, so zooming never changes their position.
    internal sealed class DrawingMark {
        internal readonly DrawingTool Tool;
        internal readonly Color Color;
        internal readonly float Width,TextSize;
        readonly PointF[] points;
        readonly string text;
        internal DrawingMark(DrawingTool tool,Color color,float width,PointF[] points,string text=null,float textSize=28) {
            if(points==null||points.Length==0)throw new ArgumentException("points");
            Tool=tool;Color=color;Width=Math.Max(1,width);this.points=(PointF[])points.Clone();this.text=text??"";TextSize=Math.Max(8,textSize);
        }
        internal void Paint(Graphics g) {
            var a=points[0];var b=points[points.Length-1];
            using(var brush=new SolidBrush(Color))using(var pen=new Pen(Color,Width)) {
                pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
                if(Tool==DrawingTool.Text) {
                    using(var font=new Font("Yu Gothic UI",TextSize,FontStyle.Regular,GraphicsUnit.Pixel))
                    using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()) {format.FormatFlags|=StringFormatFlags.NoClip;g.DrawString(text,font,brush,a,format);}
                }else if(Tool==DrawingTool.Pen) {
                    if(points.Length>1)g.DrawLines(pen,points);else g.FillEllipse(brush,a.X-Width/2,a.Y-Width/2,Width,Width);
                }else if(Tool==DrawingTool.Arrow) {
                    double length=Math.Sqrt((b.X-a.X)*(b.X-a.X)+(b.Y-a.Y)*(b.Y-a.Y));if(length<0.01)return;
                    float head=(float)Math.Min(length,Math.Max(10,Width*4));
                    float ux=(float)((b.X-a.X)/length),uy=(float)((b.Y-a.Y)/length);
                    PointF stem=new PointF(b.X-ux*head*0.65f,b.Y-uy*head*0.65f);
                    g.DrawLine(pen,a,stem);
                    g.FillPolygon(brush,new[]{b,new PointF(b.X-ux*head-uy*head/2,b.Y-uy*head+ux*head/2),new PointF(b.X-ux*head+uy*head/2,b.Y-uy*head-ux*head/2)});
                }else {
                    var rect=new RectangleF(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Abs(b.X-a.X),Math.Abs(b.Y-a.Y));
                    if(rect.Width<0.01f||rect.Height<0.01f)return;
                    if(Tool==DrawingTool.Ellipse)g.DrawEllipse(pen,rect);else g.DrawRectangle(pen,rect.X,rect.Y,rect.Width,rect.Height);
                }
            }
        }
    }
    internal sealed class AnnotationDocument {
        readonly List<DrawingMark> marks=new List<DrawingMark>();
        readonly List<DrawingMark[]> undo=new List<DrawingMark[]>();
        internal event Action Changed;
        internal int Revision {get;private set;}
        internal int Count {get {return marks.Count;}}
        internal bool CanUndo {get {return undo.Count>0;}}
        internal DrawingMark[] Snapshot() {return marks.ToArray();}
        internal bool Matches(DrawingMark[] snapshot) {
            if(snapshot==null||snapshot.Length!=marks.Count)return false;
            for(int i=0;i<marks.Count;i++)if(marks[i]!=snapshot[i])return false;return true;
        }
        void Remember() {undo.Add(Snapshot());if(undo.Count>50)undo.RemoveAt(0);}
        void Notify() {Revision++;if(Changed!=null)Changed();}
        internal void Add(DrawingMark mark) {if(mark==null)throw new ArgumentNullException("mark");Remember();marks.Add(mark);Notify();}
        internal void Undo() {if(!CanUndo)return;var previous=undo[undo.Count-1];undo.RemoveAt(undo.Count-1);marks.Clear();marks.AddRange(previous);Notify();}
        internal void Clear() {if(marks.Count==0)return;Remember();marks.Clear();Notify();}
        internal void Paint(Graphics graphics) {
            var state=graphics.Save();
            try {graphics.SmoothingMode=SmoothingMode.AntiAlias;foreach(var mark in marks)mark.Paint(graphics);}finally {graphics.Restore(state);}
        }
        internal Bitmap Render(Bitmap original) {
            var result=(Bitmap)original.Clone();
            try {using(var g=Graphics.FromImage(result))Paint(g);return result;}catch {result.Dispose();throw;}
        }
    }
}
