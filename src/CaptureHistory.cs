using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Globalization;

namespace ToruSnap {
    internal sealed class CaptureEntry : IDisposable {
        internal Bitmap Image {get;private set;}
        internal readonly DateTime TakenAt;
        internal string SavedPath {get;private set;}
        internal string SuggestedSaveName;
        internal readonly AnnotationDocument Drawings=new AnnotationDocument();
        DrawingMark[] savedDrawings;
        Bitmap thumbnail;
        int thumbnailRevision=-1;
        internal bool IsSaved {get {return SavedPath!=null&&Drawings.Matches(savedDrawings);}}
        internal CaptureEntry(Bitmap image,string path,DateTime takenAt) {Image=image;TakenAt=takenAt;if(path!=null)MarkSaved(path);}
        internal void MarkSaved(string path) {SavedPath=path;savedDrawings=Drawings.Snapshot();}
        internal Bitmap Thumbnail() {
            if(Image==null)return null;
            if(thumbnail!=null&&thumbnailRevision==Drawings.Revision)return thumbnail;
            var size=AspectResize.Fit(Drawings.RenderedSize(Image.Size),new Size(163,105));var next=new Bitmap(size.Width,size.Height);
            try {using(var g=Graphics.FromImage(next)) {
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                if(Drawings.Count==0)g.DrawImage(Image,new Rectangle(Point.Empty,size));
                else using(var rendered=Drawings.Render(Image))g.DrawImage(rendered,new Rectangle(Point.Empty,size));
            }}catch {next.Dispose();throw;}
            if(thumbnail!=null)thumbnail.Dispose();thumbnail=next;thumbnailRevision=Drawings.Revision;return thumbnail;
        }
        public override string ToString() {
            if(Image==null)return "";
            var size=Drawings.RenderedSize(Image.Size);
            return TakenAt.ToString("MM/dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+"  ·  "+size.Width+" × "+size.Height+" px  ·  "+L.T(IsSaved?"保存済み":"未保存");
        }
        public void Dispose() {if(thumbnail!=null) {thumbnail.Dispose();thumbnail=null;}if(Image!=null) {Image.Dispose();Image=null;}}
    }
    internal sealed class CaptureHistory : IDisposable {
        internal const int DefaultLimit=10,MinimumLimit=1,MaximumLimit=50;
        readonly List<CaptureEntry> entries=new List<CaptureEntry>();
        readonly ReadOnlyCollection<CaptureEntry> items;
        internal int Limit {get;private set;}
        internal ReadOnlyCollection<CaptureEntry> Items {get {return items;}}
        internal CaptureHistory(int limit) {items=entries.AsReadOnly();SetLimit(limit);}
        // Ownership of the bitmap transfers to the history after insertion succeeds.
        internal CaptureEntry Add(Bitmap image,string path,DateTime takenAt) {
            if(image==null)throw new ArgumentNullException("image");
            var entry=new CaptureEntry(image,path,takenAt);entries.Insert(0,entry);Trim();return entry;
        }
        internal void SetLimit(int limit) {Limit=Math.Max(MinimumLimit,Math.Min(MaximumLimit,limit));Trim();}
        void Trim() {while(entries.Count>Limit) {int last=entries.Count-1;var removed=entries[last];entries.RemoveAt(last);removed.Dispose();}}
        public void Dispose() {foreach(var entry in entries)entry.Dispose();entries.Clear();}
    }
}
