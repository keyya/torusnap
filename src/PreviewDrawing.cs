using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed partial class PreviewForm {
        AnnotationDocument drawings;
        ToolStrip drawingBar,actionBar;
        Button editButton;
        readonly List<ToolStripButton> toolButtons=new List<ToolStripButton>();
        ToolStripButton undoDrawing,clearDrawing,colorButton;
        ToolStripLabel widthLabel,textSizeLabel,effectStrengthLabel;
        NumericUpDown strokeWidth,textSize;
        TrackBar effectStrength;
        ToolStripControlHost strokeWidthHost,textSizeHost,effectStrengthHost;
        DrawingTool drawingTool=DrawingTool.Ellipse;
        Color drawingColor=Color.Red;
        readonly List<PointF> draftPoints=new List<PointF>();
        internal event Action<CaptureEntry> ImageEdited;
        internal event Action<bool> ModalDialogChanged;
        internal Func<bool> EditorAvailable;

        void InitializeDrawing(ToolStrip actions) {
            editButton=ToolbarButton("画像編集",0,86);editButton.Name="EditImageButton";actions.Items.Insert(0,HostButton(editButton));
            editButton.Click+=delegate {ToggleDrawing();};
            drawingBar=new ToolStrip {Name="DrawingToolbar",Dock=DockStyle.Top,GripStyle=ToolStripGripStyle.Hidden,AutoSize=false,Height=32,Visible=false,CanOverflow=true,Font=new Font("Yu Gothic UI",9),Padding=new Padding(4,2,4,2)};
            Controls.Add(drawingBar);
            string[] labels={"赤丸・楕円","四角","矢印","筆","テキスト","モザイク","ぼかし","トリミング"};
            for(int i=0;i<labels.Length;i++) {
                var tool=(DrawingTool)i;var button=new ToolStripButton(L.T(labels[i])) {Name="Tool"+tool,DisplayStyle=ToolStripItemDisplayStyle.Text,Tag=tool,Checked=i==0};
                button.Click+=delegate {ocrSelecting=false;CancelDraft();drawingTool=tool;RefreshDrawingState();};toolButtons.Add(button);drawingBar.Items.Add(button);
            }
            drawingBar.Items.Add(new ToolStripSeparator());
            colorButton=new ToolStripButton(L.T("色")) {Name="DrawingColor",DisplayStyle=ToolStripItemDisplayStyle.Text};
            colorButton.Click+=delegate {CancelDraft();using(var dialog=new ColorDialog {Color=drawingColor,FullOpen=true}) {if(ShowEditingDialog(dialog)==DialogResult.OK) {drawingColor=dialog.Color;drawingBar.Invalidate();}}};
            colorButton.Paint+=delegate(object sender,PaintEventArgs e) {using(var brush=new SolidBrush(drawingColor))e.Graphics.FillRectangle(brush,4,colorButton.Height-4,Math.Max(1,colorButton.Width-8),3);};drawingBar.Items.Add(colorButton);
            widthLabel=new ToolStripLabel(L.T("太さ"));drawingBar.Items.Add(widthLabel);
            strokeWidth=new NumericUpDown {Name="StrokeWidth",Minimum=1,Maximum=30,Value=4,Width=50,Font=new Font("Yu Gothic UI",9),AccessibleName=L.T("線の太さ（px）")};
            strokeWidth.ValueChanged+=delegate {CancelDraft();};
            strokeWidthHost=new ToolStripControlHost(strokeWidth) {AutoSize=false,Width=50,Height=24};drawingBar.Items.Add(strokeWidthHost);
            textSizeLabel=new ToolStripLabel(L.T("文字サイズ"));drawingBar.Items.Add(textSizeLabel);
            textSize=new NumericUpDown {Name="TextSize",Minimum=8,Maximum=144,Value=28,Width=54,Font=new Font("Yu Gothic UI",9),AccessibleName=L.T("文字サイズ（px）")};
            textSizeHost=new ToolStripControlHost(textSize) {AutoSize=false,Width=54,Height=24};drawingBar.Items.Add(textSizeHost);
            effectStrengthLabel=new ToolStripLabel {Name="EffectStrengthLabel"};drawingBar.Items.Add(effectStrengthLabel);
            effectStrength=new TrackBar {Name="EffectStrength",Minimum=2,Maximum=40,Value=12,SmallChange=1,LargeChange=5,TickStyle=TickStyle.None,AutoSize=false,Size=new Size(110,24),AccessibleName=L.T("加工の強度（px）")};
            effectStrength.ValueChanged+=delegate {CancelDraft();RefreshEffectStrengthLabel();};
            effectStrengthHost=new ToolStripControlHost(effectStrength) {AutoSize=false,Width=110,Height=24};drawingBar.Items.Add(effectStrengthHost);
            RefreshEffectStrengthLabel();
            drawingBar.Items.Add(new ToolStripSeparator());
            undoDrawing=new ToolStripButton(L.T("元に戻す")) {Name="UndoDrawing",DisplayStyle=ToolStripItemDisplayStyle.Text};undoDrawing.Click+=delegate {CancelDraft();if(drawings!=null)drawings.Undo();};drawingBar.Items.Add(undoDrawing);
            clearDrawing=new ToolStripButton(L.T("編集をクリア")) {Name="ClearDrawing",DisplayStyle=ToolStripItemDisplayStyle.Text};clearDrawing.Click+=delegate {CancelDraft();if(drawings!=null)drawings.Clear();};drawingBar.Items.Add(clearDrawing);
            drawingBar.Items.Add(new ToolStripSeparator());InitializeOcr();
            RefreshDrawingState();
        }
        void ToggleDrawing() {
            ocrSelecting=false;CancelDraft();bool show=!drawingBar.Visible;int height=drawingBar.Height;
            // Preserve the image viewport when adding or removing the compact tool row.
            MinimumSize=Size.Empty;drawingBar.Visible=show;Height+=show?height:-height;
            PerformLayout();RefreshDrawingState();FitWindow(false);
        }
        protected override void RefreshTheme() {
            base.RefreshTheme();
            if(actionBar!=null)Theme.ApplyMenu(actionBar);
            if(drawingBar!=null) {
                Theme.ApplyMenu(drawingBar);
                if(ocrButton!=null)Theme.ApplyMenu(ocrButton.DropDown);
                RefreshDrawingState();
            }
        }
        void RefreshDrawingLanguage() {
            if(drawingBar==null)return;
            foreach(ToolStripItem item in drawingBar.Items)item.Text=L.T(item.Text);
            foreach(ToolStripItem item in ocrButton.DropDownItems)item.Text=L.T(item.Text);
            ocrButton.ToolTipText=L.T(ocrSelecting?"読み取る範囲をドラッグします。Escでキャンセルできます。":"画像から文字を読み取ります。");
            strokeWidth.AccessibleName=L.T("線の太さ（px）");textSize.AccessibleName=L.T("文字サイズ（px）");
            effectStrength.AccessibleName=L.T("加工の強度（px）");RefreshEffectStrengthLabel();
            undoDrawing.ToolTipText=L.T("元に戻す")+" (Ctrl+Z)";
            clearDrawing.ToolTipText=L.T("トリミングや描画をすべて解除します。元に戻すこともできます。");
            toolButtons[(int)DrawingTool.Crop].ToolTipText=L.T("残したい範囲をドラッグして切り出します。");
            editButton.AccessibleDescription=L.T("描画ツールを開く／閉じる");
        }
        bool EffectTool {get {return !ocrSelecting&&(drawingTool==DrawingTool.Mosaic||drawingTool==DrawingTool.Blur);}}
        bool RegionTool {get {return ocrSelecting||EffectTool||drawingTool==DrawingTool.Crop;}}
        void RefreshEffectStrengthLabel() {effectStrengthLabel.Text=L.T("強度")+" "+effectStrength.Value+" px";}
        void RefreshDrawingState() {
            if(drawingBar==null)return;
            bool editing=drawingBar.Visible;
            editButton.BackColor=editing?Theme.Pressed:Theme.ButtonFill;
            foreach(var button in toolButtons)button.Checked=!ocrSelecting&&(DrawingTool)button.Tag==drawingTool;
            textSizeLabel.Visible=textSizeHost.Visible=!ocrSelecting&&drawingTool==DrawingTool.Text;
            colorButton.Visible=widthLabel.Visible=strokeWidthHost.Visible=!RegionTool;
            effectStrengthLabel.Visible=effectStrengthHost.Visible=EffectTool;
            undoDrawing.Enabled=drawings!=null&&drawings.CanUndo;clearDrawing.Enabled=drawings!=null&&drawings.Count>0;
            ocrButton.BackColor=ocrSelecting?Theme.Pressed:Theme.Surface;
            ocrButton.ToolTipText=L.T(ocrSelecting?"読み取る範囲をドラッグします。Escでキャンセルできます。":"画像から文字を読み取ります。");
            if(picture!=null)picture.Cursor=editing?(!ocrSelecting&&drawingTool==DrawingTool.Text?Cursors.IBeam:Cursors.Cross):Cursors.Default;
        }
        DialogResult ShowEditingDialog(CommonDialog dialog) {
            if(EditorAvailable!=null&&!EditorAvailable())return DialogResult.Cancel;
            if(ModalDialogChanged!=null)ModalDialogChanged(true);
            try {return dialog.ShowDialog(this);}finally {if(ModalDialogChanged!=null)ModalDialogChanged(false);}
        }
        void AddText(PointF point) {
            if(EditorAvailable!=null&&!EditorAvailable())return;
            if(ModalDialogChanged!=null)ModalDialogChanged(true);
            try {
                using(var dialog=new DrawingTextForm()) {
                    if(dialog.ShowDialog(this)==DialogResult.OK&&!String.IsNullOrWhiteSpace(dialog.Value))
                        drawings.Add(new DrawingMark(DrawingTool.Text,drawingColor,(float)strokeWidth.Value,new[]{point},dialog.Value,(float)textSize.Value));
                }
            }finally {if(ModalDialogChanged!=null)ModalDialogChanged(false);}
        }
        internal static RectangleF ImageBounds(Size viewport,Size pixels,bool actual) {
            if(actual)return new RectangleF(PointF.Empty,pixels);
            float scale=Math.Min((float)viewport.Width/pixels.Width,(float)viewport.Height/pixels.Height);
            return new RectangleF((viewport.Width-pixels.Width*scale)/2,(viewport.Height-pixels.Height*scale)/2,pixels.Width*scale,pixels.Height*scale);
        }
        internal static PointF ToImagePoint(Point point,RectangleF bounds,Size pixels,bool includeEdge=false) {
            int inset=includeEdge?0:1;
            return new PointF(Math.Max(0,Math.Min(pixels.Width-inset,(point.X-bounds.X)*pixels.Width/bounds.Width)),Math.Max(0,Math.Min(pixels.Height-inset,(point.Y-bounds.Y)*pixels.Height/bounds.Height)));
        }
        RectangleF CurrentImageBounds() {return ImageBounds(picture.ClientSize,image.Size,actualPixels);}
        void DrawingMouseDown(object sender,MouseEventArgs e) {
            if(!drawingBar.Visible||image==null||e.Button!=MouseButtons.Left)return;
            RectangleF bounds=CurrentImageBounds();if(!bounds.Contains(e.Location))return;
            var point=ToImagePoint(e.Location,bounds,image.Size,RegionTool);
            if(!ocrSelecting&&drawingTool==DrawingTool.Text) {AddText(point);return;}
            CancelDraft();draftPoints.Add(point);if(ocrSelecting||drawingTool!=DrawingTool.Pen)draftPoints.Add(point);
            picture.Capture=true;picture.Invalidate();
        }
        void DrawingMouseMove(object sender,MouseEventArgs e) {
            if(draftPoints.Count==0)return;
            var point=ToImagePoint(e.Location,CurrentImageBounds(),image.Size,RegionTool);
            if(!ocrSelecting&&drawingTool==DrawingTool.Pen) {var last=draftPoints[draftPoints.Count-1];if(Math.Abs(last.X-point.X)+Math.Abs(last.Y-point.Y)>=0.5f)draftPoints.Add(point);}
            else draftPoints[draftPoints.Count-1]=point;
            picture.Invalidate();
        }
        void DrawingMouseUp(object sender,MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left||draftPoints.Count==0)return;
            DrawingMouseMove(sender,e);
            if(ocrSelecting)ReadOcrSelection();else FinishDraft();
        }
        DrawingMark Draft() {return new DrawingMark(drawingTool,drawingColor,(float)strokeWidth.Value,draftPoints.ToArray(),effectStrength:effectStrength.Value);}
        void FinishDraft() {
            if(draftPoints.Count==0)return;
            if(ocrSelecting) {StopOcrSelection();return;}
            var first=draftPoints[0];var last=draftPoints[draftPoints.Count-1];
            bool valid=drawingTool==DrawingTool.Pen||drawingTool==DrawingTool.Arrow?(drawingTool==DrawingTool.Pen||Math.Abs(first.X-last.X)+Math.Abs(first.Y-last.Y)>1):Math.Abs(first.X-last.X)>1&&Math.Abs(first.Y-last.Y)>1;
            var mark=valid?Draft():null;
            if(drawingTool==DrawingTool.Crop) {
                var draft=Draft();var crop=draft.CropBounds(image.Size);
                mark=crop.Width>0&&crop.Height>0&&crop.Size!=image.Size?draft:null;
            }
            CancelDraft();if(mark!=null&&drawings!=null)drawings.Add(mark);
        }
        void CancelDraft() {draftPoints.Clear();if(picture!=null) {picture.Capture=false;picture.Invalidate();}}
        void PaintDraft(object sender,PaintEventArgs e) {
            if(image==null||draftPoints.Count==0)return;
            var bounds=CurrentImageBounds();var state=e.Graphics.Save();
            try {
                e.Graphics.SetClip(bounds);
                var draft=Draft();
                if(RegionTool) {
                    var area=draft.Bounds;
                    float xScale=bounds.Width/image.Width,yScale=bounds.Height/image.Height;
                    var selection=new RectangleF(bounds.X+area.X*xScale,bounds.Y+area.Y*yScale,area.Width*xScale,area.Height*yScale);
                    if(ocrSelecting||drawingTool==DrawingTool.Crop)using(var shade=new Region(bounds))using(var brush=new SolidBrush(Color.FromArgb(135,Color.Black))) {
                        shade.Exclude(selection);e.Graphics.FillRegion(brush,shade);
                    }
                    using(var outline=new Pen(Color.Black,2))using(var dash=new Pen(Color.White,1)) {
                        dash.DashStyle=DashStyle.Dash;
                        e.Graphics.DrawRectangle(outline,selection.X,selection.Y,selection.Width,selection.Height);
                        e.Graphics.DrawRectangle(dash,selection.X,selection.Y,selection.Width,selection.Height);
                    }
                }else {
                    e.Graphics.TranslateTransform(bounds.X,bounds.Y);e.Graphics.ScaleTransform(bounds.Width/image.Width,bounds.Height/image.Height);
                    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;draft.Paint(e.Graphics);
                }
            }finally {e.Graphics.Restore(state);}
        }
        void DrawingsChanged() {
            if(sourceImage==null)return;
            var next=drawings.Render(sourceImage);picture.Image=next;var previous=image;image=next;
            bool resized=previous!=null&&previous.Size!=next.Size;
            if(previous!=null)previous.Dispose();
            if(resized) {LayoutImage();FitWindow(actualPixels);}
            previewMessage=displayedEntry!=null&&displayedEntry.IsSaved?"保存済み":"未保存";
            RefreshLanguage();RefreshDrawingState();picture.Invalidate();
            if(displayedEntry!=null&&ImageEdited!=null)ImageEdited(displayedEntry);
        }
    }
    internal sealed class DrawingTextForm : ThemedForm {
        readonly TextBox input;
        internal string Value {get {return input.Text;}}
        internal DrawingTextForm() {
            Text=L.T("テキストを追加");ClientSize=new Size(420,230);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;Font=new Font("Yu Gothic UI",10);KeyPreview=true;
            input=new TextBox {Name="DrawingText",Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,Location=new Point(16,16),Size=new Size(388,150),AccessibleName=L.T("テキスト")};Controls.Add(input);
            var add=Theme.Button("追加",212,184,92,30);add.DialogResult=DialogResult.OK;Theme.PrimaryButton(add);Controls.Add(add);
            var cancel=Theme.Button("キャンセル",312,184,92,30);cancel.DialogResult=DialogResult.Cancel;Controls.Add(cancel);CancelButton=cancel;
            Controls.Add(Theme.Label("Ctrl+Enter で追加",16,184,190,30,9,Theme.Muted));
            KeyDown+=delegate(object sender,KeyEventArgs e) {if(e.Control&&e.KeyCode==Keys.Enter) {DialogResult=DialogResult.OK;e.SuppressKeyPress=true;Close();}};
            Shown+=delegate {input.Focus();};RefreshTheme();RefreshLanguage();
        }
    }
}
