using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed partial class PreviewForm : ThemedForm, IMessageFilter {
        Bitmap image,sourceImage;
        readonly PictureBox picture;
        readonly Panel surface,bar,footer;
        readonly Label info;
        readonly Button zoom;
        readonly ComboBox historyPicker;
        IList<CaptureEntry> availableHistory;
        CaptureEntry historySelection,displayedEntry;
        bool refreshingHistory;
        internal event Action<CaptureEntry> HistorySelected;
        internal event Action<CaptureEntry> ImageSaved;
        readonly ToolTip tip = new ToolTip();
        bool actualPixels;
        bool movingPreview,imageOnly,restoreDrawing,restoreActualPixels;
        Point dragOffset,restoreScroll;
        Size restoreViewport;
        bool resizeHover;
        bool fitting;
        Rectangle resizeStart;
        string suggestedFilename;
        Settings namingSettings;
        string imagePath,previewMessage;
        internal PreviewForm() {
            Text=AppInfo.WindowTitle(L.T("スクリーンショット — ToruSnap")); ClientSize=new Size(950,650); MinimumSize=new Size(790,360); MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen; BackColor=Theme.Paper; Font=new Font("Yu Gothic UI",10);KeyPreview=true;TopMost=true;
            bar=new Panel {Dock=DockStyle.Top,Height=30,BackColor=Theme.Surface,Tag=ThemeRole.Surface}; Controls.Add(bar);
            var details=new Panel {Dock=DockStyle.Fill,Tag=ThemeRole.Surface};bar.Controls.Add(details);
            info=Theme.Label("",0,0,380,30,9,Theme.Ink); info.Dock=DockStyle.Fill;info.Padding=new Padding(12,0,0,0);info.AutoEllipsis=true;details.Controls.Add(info);
            historyPicker=new ThemedComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,DropDownWidth=520,MaxDropDownItems=8,AccessibleName=L.T("撮影履歴"),Visible=false};details.Controls.Add(historyPicker);
            historyPicker.SelectedIndexChanged+=delegate {if(!refreshingHistory&&HistorySelected!=null) {var entry=historyPicker.SelectedItem as CaptureEntry;if(entry!=null)HistorySelected(entry);}};
            actionBar=new ToolStrip {Dock=DockStyle.Right,LayoutStyle=ToolStripLayoutStyle.HorizontalStackWithOverflow,AutoSize=false,Width=408,GripStyle=ToolStripGripStyle.Hidden,Margin=Padding.Empty,Padding=Padding.Empty,CanOverflow=true};bar.Controls.Add(actionBar);
            bar.Resize+=delegate {actionBar.Width=Math.Min(408,Math.Max(60,bar.ClientSize.Width-60));};
            zoom=ToolbarButton(L.T("実寸表示"),90,85);zoom.Click+=delegate {actualPixels=true;LayoutImage();FitWindow(true);};actionBar.Items.Add(HostButton(zoom));
            var copy=ToolbarButton(L.T("コピー"),179,65);copy.Click+=delegate {CopyImage();};actionBar.Items.Add(HostButton(copy));
            var save=ToolbarButton(L.T("名前を付けて保存"),248,154);actionBar.Items.Add(HostButton(save));save.Click+=delegate {SaveAs();};
            InitializeDrawing(actionBar);
            footer=new Panel {Dock=DockStyle.Bottom,Height=24,BackColor=Theme.Surface,Tag=ThemeRole.Surface};Controls.Add(footer);
            var pin=new CheckBox {Text=L.T("常に手前に表示"),Checked=true,AutoSize=false,Location=new Point(12,2),Size=new Size(160,20),Font=new Font("Yu Gothic UI",9),Margin=Padding.Empty,Padding=Padding.Empty};pin.CheckedChanged+=delegate {TopMost=pin.Checked;};footer.Controls.Add(pin);
            var hint=Theme.Label(L.T("Ctrl+C  コピー    Ctrl+S  保存    右クリック  画像のみ    Esc  閉じる"),190,0,490,24,9,Theme.Muted);footer.Controls.Add(hint);
            surface=new Panel {Dock=DockStyle.Fill,AutoScroll=true,BackColor=Theme.Canvas,Tag=ThemeRole.Canvas}; Controls.Add(surface);surface.BringToFront();
            picture=new PictureBox {BackColor=Color.Transparent};surface.Controls.Add(picture);surface.Resize+=delegate {LayoutImage();};
            bar.SendToBack();
            picture.Paint+=PaintDraft;picture.MouseDown+=DrawingMouseDown;picture.MouseMove+=DrawingMouseMove;picture.MouseUp+=DrawingMouseUp;
            picture.MouseDown+=StartPreviewMove;
            picture.MouseMove+=MovePreview;
            picture.MouseUp+=delegate(object sender,MouseEventArgs e) {if(e.Button==MouseButtons.Left)EndPreviewMove();};
            foreach(Control control in new Control[]{picture,surface,bar,details,info,footer,hint})control.MouseClick+=PreviewClick;
            picture.MouseCaptureChanged+=delegate {if(!picture.Capture) {movingPreview=false;CancelDraft();}};
            KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Control&&e.KeyCode==Keys.C) {CopyImage();e.SuppressKeyPress=true;}
                if(e.Control&&e.KeyCode==Keys.S) {SaveAs();e.SuppressKeyPress=true;}
                if(e.Control&&e.KeyCode==Keys.Z&&drawings!=null) {CancelDraft();drawings.Undo();e.SuppressKeyPress=true;}
                if(e.KeyCode==Keys.Escape) {if(movingPreview)EndPreviewMove();else if(ocrSelecting&&drawingBar.Visible)StopOcrSelection();else if(draftPoints.Count>0)CancelDraft();else Close();e.SuppressKeyPress=true;}
            };
            FormClosing+=delegate {CancelDraft();};
            Application.AddMessageFilter(this);
            RefreshTheme();
            RefreshLanguage();
        }
        protected override void RefreshLanguage() {
            base.RefreshLanguage();Text=AppInfo.WindowTitle(L.T("スクリーンショット — ToruSnap"));
            RefreshHistoryPicker();
            RefreshDrawingLanguage();
            if(image!=null&&info!=null) {
                info.Text=image.Width+" × "+image.Height+" px  ·  "+L.T(previewMessage);
                tip.SetToolTip(info,String.IsNullOrEmpty(imagePath)?L.T(previewMessage):imagePath);
                tip.SetToolTip(historyPicker,String.IsNullOrEmpty(imagePath)?L.T(previewMessage):imagePath);
            }
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {Application.RemoveMessageFilter(this);if(drawings!=null)drawings.Changed-=DrawingsChanged;picture.Image=null;if(image!=null) {image.Dispose();image=null;}if(sourceImage!=null) {sourceImage.Dispose();sourceImage=null;}tip.Dispose();}
            base.Dispose(disposing);
        }
        internal static int CornerHitTest(Rectangle bounds,Point point,int size) {
            if(!bounds.Contains(point))return 0;
            bool left=point.X<bounds.Left+size,right=point.X>=bounds.Right-size;
            bool top=point.Y<bounds.Top+size,bottom=point.Y>=bounds.Bottom-size;
            if(top&&left)return 13; if(top&&right)return 14;
            if(bottom&&left)return 16; if(bottom&&right)return 17;
            return 0;
        }
        int ResizeCorner(Point point) {
            if(WindowState!=FormWindowState.Normal)return 0;
            uint dpi=Native.GetDpiForWindow(Handle);if(dpi==0)dpi=96;
            int grip=(int)(24*dpi/96);
            if(imageOnly)grip=Math.Min(grip,Math.Min(Width,Height)/4);
            return CornerHitTest(Bounds,point,grip);
        }
        protected override void WndProc(ref Message message) {
            if(message.Msg==0x0231)resizeStart=Bounds; // WM_ENTERSIZEMOVE
            if(message.Msg==0x0214&&image!=null) { // WM_SIZING: constrain the image area, excluding window chrome.
                ExitActualPixels();
                var rect=(Native.RECT)Marshal.PtrToStructure(message.LParam,typeof(Native.RECT));
                Size chrome,minimum,maximum;GetSizeLimits(Screen.FromRectangle(rect.Rectangle).WorkingArea,out chrome,out minimum,out maximum);
                Rectangle adjusted=AspectResize.Constrain(rect.Rectangle,message.WParam.ToInt32(),resizeStart,image.Size,chrome,minimum,maximum);
                rect.Left=adjusted.Left;rect.Top=adjusted.Top;rect.Right=adjusted.Right;rect.Bottom=adjusted.Bottom;
                Marshal.StructureToPtr(rect,message.LParam,false);message.Result=new IntPtr(1);return;
            }
            base.WndProc(ref message);
            if(message.Msg==0x0232) {if(Size!=resizeStart.Size) {ExitActualPixels();FitWindow(false);}return;} // Also normalize sizes applied by window snapping.
            if(message.Msg!=0x0084)return; // WM_NCHITTEST
            int nativeHit=message.Result.ToInt32();
            // Keep the system menu and caption buttons clickable.
            if(nativeHit==3||nativeHit==8||nativeHit==9||nativeHit==20||nativeHit==21)return;
            long packed=message.LParam.ToInt64();
            int corner=ResizeCorner(new Point(unchecked((short)(packed&0xffff)),unchecked((short)((packed>>16)&0xffff))));
            if(corner!=0)message.Result=new IntPtr(corner);
        }
        public bool PreFilterMessage(ref Message message) {
            if(message.Msg!=0x0200&&message.Msg!=0x0201)return false; // Client mouse move / left down
            var target=Control.FromChildHandle(message.HWnd);
            if(target==null||target.FindForm()!=this)return false;
            // Mouse messages over child panels do not reach the form's hit test.
            // Leave buttons, including the always-on-top checkbox, usable.
            if(target is ButtonBase||target is TextBoxBase||target is UpDownBase||target is ComboBox||target is TrackBar||target is ToolStrip||target is ToolStripPanel||draftPoints.Count>0||movingPreview||(target==picture&&drawingBar.Visible)) {if(resizeHover) {Cursor.Current=target.Cursor;resizeHover=false;}return false;}
            long packed=message.LParam.ToInt64();
            Point point=target.PointToScreen(new Point(unchecked((short)(packed&0xffff)),unchecked((short)((packed>>16)&0xffff))));
            int corner=ResizeCorner(point);
            if(corner==0) {
                if(resizeHover) {Cursor.Current=target.Cursor;resizeHover=false;}
                return false;
            }
            if(message.Msg==0x0200) {Cursor.Current=corner==13||corner==17?Cursors.SizeNWSE:Cursors.SizeNESW;resizeHover=true;}
            else {
                Native.ReleaseCapture();
                var position=new IntPtr(unchecked((int)(((point.Y&0xffff)<<16)|(point.X&0xffff))));
                Native.SendMessage(Handle,0x00A1,new IntPtr(corner),position); // WM_NCLBUTTONDOWN starts native resizing
            }
            return true;
        }
        void PreviewClick(object sender,MouseEventArgs e) {
            if(e.Button==MouseButtons.Right&&!movingPreview&&draftPoints.Count==0)ToggleImageOnly();
        }
        void StartPreviewMove(object sender,MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left||drawingBar.Visible||image==null||WindowState!=FormWindowState.Normal)return;
            if(!CurrentImageBounds().Contains(e.Location))return;
            var screen=picture.PointToScreen(e.Location);
            dragOffset=new Point(screen.X-Left,screen.Y-Top);
            movingPreview=true;picture.Capture=true;
        }
        void MovePreview(object sender,MouseEventArgs e) {
            if(!movingPreview)return;
            if(e.Button!=MouseButtons.Left) {EndPreviewMove();return;}
            var screen=picture.PointToScreen(e.Location);
            Location=new Point(screen.X-dragOffset.X,screen.Y-dragOffset.Y);
        }
        void EndPreviewMove() {
            if(!movingPreview)return;
            movingPreview=false;picture.Capture=false;
        }
        void ToggleImageOnly() {
            if(image==null||WindowState!=FormWindowState.Normal)return;
            var viewport=new Rectangle(surface.PointToScreen(Point.Empty),surface.Size);
            if(!imageOnly) {
                restoreDrawing=drawingBar.Visible;
                restoreActualPixels=actualPixels;
                restoreScroll=new Point(-surface.AutoScrollPosition.X,-surface.AutoScrollPosition.Y);
                restoreViewport=surface.Size;
            }else if(restoreActualPixels)viewport.Size=restoreViewport;
            // Keep the image in place while changing the non-client frame and tool rows.
            MinimumSize=Size.Empty;
            SuspendLayout();
            try {
                imageOnly=!imageOnly;
                actualPixels=!imageOnly&&restoreActualPixels;
                bar.Visible=footer.Visible=!imageOnly;
                drawingBar.Visible=!imageOnly&&restoreDrawing;
                FormBorderStyle=imageOnly?FormBorderStyle.None:FormBorderStyle.Sizable;
            }finally {ResumeLayout(true);}
            LayoutImage();
            var origin=surface.PointToScreen(Point.Empty);
            Bounds=new Rectangle(viewport.X-(origin.X-Left),viewport.Y-(origin.Y-Top),
                viewport.Width+Width-surface.Width,viewport.Height+Height-surface.Height);
            FitWindow(false);
            if(actualPixels)surface.AutoScrollPosition=restoreScroll;
            RefreshDrawingState();
        }
        static Button ToolbarButton(string text,int x,int width) {
            var button=Theme.Button(text,x,3,width,24);
            button.Font=new Font("Yu Gothic UI",9);button.Margin=Padding.Empty;button.Padding=Padding.Empty;
            button.Tag=ThemeRole.Toolbar;button.FlatAppearance.BorderSize=1;Theme.ApplyTree(button);
            return button;
        }
        static ToolStripControlHost HostButton(Button button) {return new ToolStripControlHost(button) {AutoSize=false,Size=button.Size,Margin=new Padding(2,3,2,3),Padding=Padding.Empty};}
        internal void SetHistory(IList<CaptureEntry> entries,CaptureEntry selected) {availableHistory=entries;historySelection=selected;RefreshHistoryPicker();}
        void RefreshHistoryPicker() {
            if(historyPicker==null)return;
            refreshingHistory=true;historyPicker.BeginUpdate();
            try {
                historyPicker.Items.Clear();
                if(availableHistory!=null)foreach(var entry in availableHistory)historyPicker.Items.Add(entry);
                historyPicker.SelectedItem=historySelection;
                bool show=historyPicker.Items.Count>0;historyPicker.Visible=show;info.Visible=!show;
                if(show)historyPicker.BringToFront();
            }finally {historyPicker.EndUpdate();refreshingHistory=false;}
        }
        internal void Display(Bitmap bitmap,string path,string message,Settings settings=null,DateTime? timestamp=null,CaptureEntry entry=null) {
            EndPreviewMove();restoreActualPixels=false;
            StopOcrSelection();CancelDraft();if(drawings!=null)drawings.Changed-=DrawingsChanged;
            picture.Image=null;if(sourceImage!=null)sourceImage.Dispose();sourceImage=(Bitmap)bitmap.Clone();
            drawings=entry==null?new AnnotationDocument():entry.Drawings;drawings.Changed+=DrawingsChanged;
            if(image!=null)image.Dispose();image=drawings.Render(sourceImage);picture.Image=image;
            namingSettings=settings??Settings.Defaults();
            suggestedFilename=entry!=null&&!String.IsNullOrEmpty(entry.SuggestedSaveName)?entry.SuggestedSaveName:String.IsNullOrEmpty(path)?ToruSnap.Capture.FileName(namingSettings,timestamp??DateTime.Now):Path.GetFileName(path);
            displayedEntry=entry;imagePath=path;previewMessage=message;RefreshLanguage();
            RefreshDrawingState();
            actualPixels=false;LayoutImage(); if(WindowState!=FormWindowState.Normal) WindowState=FormWindowState.Normal;Show();FitWindow(false);Activate();
        }
        void GetSizeLimits(Rectangle work,out Size chrome,out Size minimum,out Size maximum) {
            chrome=new Size(Width-surface.Width,Height-surface.Height);
            maximum=new Size(Math.Max(1,work.Width-chrome.Width),Math.Max(1,work.Height-chrome.Height));
            Size largest=AspectResize.Fit(image.Size,maximum);
            double minScale=Math.Min(1,Math.Max(340.0/image.Width,100.0/image.Height));
            minimum=AspectResize.Fit(image.Size,new Size(Math.Min(largest.Width,Math.Max(1,(int)Math.Round(image.Width*minScale))),Math.Min(largest.Height,Math.Max(1,(int)Math.Round(image.Height*minScale)))));
        }
        void FitWindow(bool nativeSize) {
            if(image==null||surface==null||fitting||WindowState!=FormWindowState.Normal)return;
            fitting=true;
            try {
                PerformLayout();Rectangle work=Screen.FromRectangle(Bounds).WorkingArea;
                Size chrome,minimum,maximum;GetSizeLimits(work,out chrome,out minimum,out maximum);
                MinimumSize=Size.Empty;
                Size available=nativeSize?new Size(Math.Min(maximum.Width,image.Width),Math.Min(maximum.Height,image.Height)):new Size(Math.Min(maximum.Width,Math.Max(minimum.Width,surface.Width)),Math.Min(maximum.Height,Math.Max(minimum.Height,surface.Height)));
                Size viewport=AspectResize.Fit(image.Size,available);
                Size target=new Size(viewport.Width+chrome.Width,viewport.Height+chrome.Height);
                int x=Math.Max(work.Left,Math.Min(work.Right-target.Width,Left));
                int y=Math.Max(work.Top,Math.Min(work.Bottom-target.Height,Top));
                Bounds=new Rectangle(new Point(x,y),target);
                MinimumSize=new Size(minimum.Width+chrome.Width,minimum.Height+chrome.Height);
            }finally {fitting=false;}
        }
        void ExitActualPixels() {restoreActualPixels=false;if(actualPixels) {actualPixels=false;LayoutImage();}}
        void LayoutImage() {
            if(image==null) return;
            surface.AutoScroll=actualPixels;surface.AutoScrollPosition=Point.Empty;
            picture.Dock=actualPixels?DockStyle.None:DockStyle.Fill;picture.SizeMode=actualPixels?PictureBoxSizeMode.Normal:PictureBoxSizeMode.Zoom;
            if(actualPixels) {picture.Location=Point.Empty;picture.Size=image.Size;}
        }
        void CopyImage() { try {FinishDraft();if(image!=null) Clipboard.SetImage(image);}catch(Exception ex) {MessageBox.Show(this,L.T("コピーできませんでした。\n")+ex.Message,"ToruSnap");} }
        internal SaveFileDialog CreateSaveDialog() {
            string directory=String.IsNullOrEmpty(imagePath)?null:Path.GetDirectoryName(imagePath);
            if(!Directory.Exists(directory))directory=namingSettings.Folder;
            if(!Directory.Exists(directory))directory=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if(!Directory.Exists(directory))directory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if(!Directory.Exists(directory))directory=AppDomain.CurrentDomain.BaseDirectory;
            directory=Path.GetFullPath(directory);
            return new SaveFileDialog {Filter=ImageWriter.DialogFilter,FileName=ImageWriter.AvailableSavePath(directory,suggestedFilename),FilterIndex=ImageWriter.FilterIndex(suggestedFilename),AddExtension=true,InitialDirectory=directory,RestoreDirectory=true,OverwritePrompt=true};
        }
        void SaveAs() {
            if(image==null) return;
            using(var dialog=CreateSaveDialog()) {
                string proposedStem=Path.GetFileNameWithoutExtension(dialog.FileName),baseName=suggestedFilename;
                FinishDraft();if(ShowEditingDialog(dialog)!=DialogResult.OK) return;
                try {SaveDialogSelection(dialog,proposedStem,baseName);}
                catch(Exception ex) {MessageBox.Show(this,L.T("保存できませんでした。\n")+ex.Message,"ToruSnap");}
            }
        }
        internal void SaveDialogSelection(SaveFileDialog dialog,string proposedStem,string baseName) {
            // Retain the original base for automatic suggestions (_1 -> _2), including
            // after reopening the preview. A name entered by the user becomes the new base.
            string nextBase=String.Equals(Path.GetFileNameWithoutExtension(dialog.FileName),proposedStem,StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(baseName)+Path.GetExtension(dialog.FileName):null;
            SaveTo(dialog.FileName,ImageWriter.FilterFormat(dialog.FilterIndex),nextBase);
        }
        internal void SaveTo(string path,string format,string nextSuggestedName=null) {
            FinishDraft();
            if(image==null)throw new InvalidOperationException(L.T("保存する画像がありません。"));
            ImageWriter.SaveAs(image,path,format,namingSettings.ImageQuality);
            imagePath=Path.GetFullPath(path);suggestedFilename=nextSuggestedName??Path.GetFileName(imagePath);previewMessage="保存済み";
            if(displayedEntry!=null) {displayedEntry.SuggestedSaveName=suggestedFilename;displayedEntry.MarkSaved(imagePath);}
            RefreshLanguage();
            if(displayedEntry!=null&&ImageSaved!=null)ImageSaved(displayedEntry);
        }
    }
}
