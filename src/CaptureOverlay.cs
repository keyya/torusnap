using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed class CaptureOverlay : Form {
        readonly Bitmap desktop;
        readonly Rectangle screen;
        readonly List<WindowTarget> windows;
        readonly bool pickWindow;
        readonly Panel actions;
        readonly Button confirmButton;
        Rectangle selection, original;
        Point anchor;
        bool dragging;
        int mode, edgeX, edgeY;
        string windowTitle = "";
        internal Bitmap Result;
        internal Rectangle ConfirmedRegion {get;private set;}
        static readonly Color Accent = Color.FromArgb(88, 235, 198);
        internal CaptureOverlay(Bitmap image, Rectangle bounds, bool windowMode) {
            desktop = image; screen = bounds; pickWindow = windowMode;
            Text = windowMode ? L.T("ウィンドウを選択 — ToruSnap") : L.T("範囲を選択 — ToruSnap");
            windows = windowMode ? Native.Windows(bounds) : null;
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
            Bounds = bounds; TopMost = true; ShowInTaskbar = false; DoubleBuffered = true; KeyPreview = true;
            Cursor = windowMode ? Cursors.Hand : Cursors.Cross;
            Font = new Font("Yu Gothic UI", 11);
            if (!windowMode) {
                actions = new Panel { Size = new Size(262, 52), BackColor = Color.FromArgb(19, 31, 42), Cursor = Cursors.Default };
                confirmButton = Theme.Button(L.T("決定  (Enter)"), 8, 8, 116, 36);
                Theme.PrimaryButton(confirmButton);
                confirmButton.Enabled = false; confirmButton.Click += delegate { Confirm(); };
                var cancelButton = Theme.Button(L.T("キャンセル"), 132, 8, 122, 36);
                cancelButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                actions.Controls.Add(confirmButton); actions.Controls.Add(cancelButton); Controls.Add(actions);
                AcceptButton = confirmButton; CancelButton = cancelButton;
            }
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); PositionActions(); Activate(); Focus(); }
        void PositionActions() {
            if (actions == null) return;
            confirmButton.Enabled = selection.Width >= 2 && selection.Height >= 2;
            Rectangle absolute = selection;
            absolute.Offset(screen.Location);
            Rectangle monitor = selection.IsEmpty ? Screen.FromPoint(Cursor.Position).Bounds : Screen.FromRectangle(absolute).Bounds;
            monitor.Offset(-screen.X, -screen.Y);
            int x = selection.IsEmpty ? monitor.Right - actions.Width - 24 : selection.Right - actions.Width;
            int y = selection.IsEmpty ? monitor.Top + 80 : selection.Bottom + 18;
            if (y + actions.Height > monitor.Bottom - 12) y = selection.Top - actions.Height - 18;
            if (y < monitor.Top + 12) y = monitor.Bottom - actions.Height - 12;
            actions.Location = new Point(Math.Max(monitor.Left + 12, Math.Min(monitor.Right - actions.Width - 12, x)), Math.Max(monitor.Top + 12, y));
            actions.Visible = true; actions.BringToFront();
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics; g.DrawImageUnscaled(desktop, 0, 0);
            using (var region = new Region(ClientRectangle)) {
                if (!selection.IsEmpty) region.Exclude(selection);
                using (var brush = new SolidBrush(Color.FromArgb(125, 8, 17, 26))) g.FillRegion(brush, region);
            }
            if (selection.Width > 0 && selection.Height > 0) {
                using (var pen = new Pen(Accent, 2)) g.DrawRectangle(pen, selection.X, selection.Y, selection.Width-1, selection.Height-1);
                if (!pickWindow) foreach (Point p in Handles()) using (var b = new SolidBrush(Accent)) g.FillRectangle(b, p.X-4, p.Y-4, 8, 8);
                string size = selection.Width + " × " + selection.Height + " px";
                if (pickWindow) size = windowTitle + "   /   " + size;
                Badge(g, size, selection.Left, Math.Min(ClientSize.Height-40, selection.Bottom+10));
            }
            Point cursor = PointToClient(Cursor.Position);
            var monitor = Screen.FromPoint(Cursor.Position).Bounds; monitor.Offset(-screen.X, -screen.Y);
            string hint = pickWindow ? L.T("ウィンドウをクリックして撮影   ·   Esc でキャンセル") : selection.IsEmpty ? L.T("ドラッグで範囲を選択   ·   Esc でキャンセル") : L.T("範囲の移動・サイズ調整   ·   決定 / Enter で撮影   ·   Esc でキャンセル");
            Size text = TextRenderer.MeasureText(hint, Font);
            Badge(g, hint, monitor.Left + (monitor.Width-text.Width-28)/2, monitor.Top+28);
        }
        void Badge(Graphics g, string text, int x, int y) {
            var size = TextRenderer.MeasureText(text, Font); int width = Math.Min(ClientSize.Width, size.Width+28);
            var rect = new Rectangle(Math.Max(0, Math.Min(ClientSize.Width-width, x)), Math.Max(0,y), width, 34);
            using (var b = new SolidBrush(Color.FromArgb(240, 19, 31, 42))) g.FillRectangle(b, rect);
            TextRenderer.DrawText(g, text, Font, new Rectangle(rect.X+14,rect.Y,rect.Width-28,rect.Height), Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
        Point[] Handles() { return new [] { new Point(selection.Left,selection.Top), new Point(selection.Left+selection.Width/2,selection.Top), new Point(selection.Right,selection.Top), new Point(selection.Right,selection.Top+selection.Height/2), new Point(selection.Right,selection.Bottom), new Point(selection.Left+selection.Width/2,selection.Bottom), new Point(selection.Left,selection.Bottom), new Point(selection.Left,selection.Top+selection.Height/2) }; }
        bool HitHandle(Point p) {
            if (selection.IsEmpty) return false;
            foreach (Point h in Handles()) if (Math.Abs(p.X-h.X)<=10 && Math.Abs(p.Y-h.Y)<=10) {
                edgeX = h.X == selection.Left ? -1 : h.X == selection.Right ? 1 : 0;
                edgeY = h.Y == selection.Top ? -1 : h.Y == selection.Bottom ? 1 : 0; return true;
            }
            return false;
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (e.Button != MouseButtons.Left) return;
            if (pickWindow) { Pick(e.Location); Confirm(); return; }
            if (e.Clicks >= 2 && selection.Contains(e.Location)) { Confirm(); return; }
            anchor = e.Location; original = selection;
            mode = HitHandle(e.Location) ? 2 : selection.Contains(e.Location) ? 1 : 0;
            if (mode == 0) selection = Rectangle.Empty;
            dragging = true; Capture = true;
            actions.Visible = false;
        }
        void Pick(Point point) {
            selection = Rectangle.Empty; windowTitle = "";
            var absolute = new Point(point.X+screen.X, point.Y+screen.Y);
            foreach (var target in windows) if (target.Bounds.Contains(absolute)) { selection = target.Bounds; selection.Offset(-screen.X,-screen.Y); windowTitle = target.Title; break; }
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if (pickWindow) { Pick(e.Location); Invalidate(); return; }
            if (dragging) {
                Point p = new Point(Math.Max(0,Math.Min(ClientSize.Width,e.X)),Math.Max(0,Math.Min(ClientSize.Height,e.Y)));
                if (mode == 0) selection = CaptureBetween(anchor,p);
                else if (mode == 1) selection = new Rectangle(Math.Max(0,Math.Min(ClientSize.Width-original.Width,original.X+p.X-anchor.X)), Math.Max(0,Math.Min(ClientSize.Height-original.Height,original.Y+p.Y-anchor.Y)),original.Width,original.Height);
                else {
                    int left = edgeX < 0 ? p.X : original.Left, right = edgeX > 0 ? p.X : original.Right;
                    int top = edgeY < 0 ? p.Y : original.Top, bottom = edgeY > 0 ? p.Y : original.Bottom;
                    selection = CaptureBetween(new Point(left,top),new Point(right,bottom));
                }
                Invalidate();
            } else if (HitHandle(e.Location)) Cursor = edgeX == 0 ? Cursors.SizeNS : edgeY == 0 ? Cursors.SizeWE : edgeX == edgeY ? Cursors.SizeNWSE : Cursors.SizeNESW;
            else Cursor = selection.Contains(e.Location) ? Cursors.SizeAll : Cursors.Cross;
        }
        static Rectangle CaptureBetween(Point a, Point b) { return ToruSnap.Capture.Between(a,b); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragging = false; Capture = false; PositionActions(); }
        protected override void OnKeyDown(KeyEventArgs e) { if(pickWindow) { if(e.KeyCode == Keys.Escape) Close(); if(e.KeyCode == Keys.Enter) Confirm(); } base.OnKeyDown(e); }
        void Confirm() {
            if (selection.Width < 2 || selection.Height < 2) return;
            Result = desktop.Clone(selection, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var region=selection;region.Offset(screen.Location);ConfirmedRegion=region;
            DialogResult = DialogResult.OK; Close();
        }
    }
}
