using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ToruSnap {
    internal enum ThemeRole { Default, Muted, Accent, Primary, Surface, Canvas, Example, Toolbar }
    internal static class Theme {
        internal static bool Dark {get;private set;}
        internal static event EventHandler Changed;
        internal static Color Ink {get {return Dark?Color.FromArgb(230,237,243):Color.FromArgb(27,43,53);}}
        internal static Color Muted {get {return Dark?Color.FromArgb(160,175,189):Color.FromArgb(96,112,124);}}
        internal static Color Accent {get {return Dark?Color.FromArgb(89,222,190):Color.FromArgb(0,119,99);}}
        internal static Color Primary {get {return Color.FromArgb(0,119,99);}}
        internal static Color Paper {get {return Dark?Color.FromArgb(22,27,34):Color.FromArgb(245,247,249);}}
        internal static Color Surface {get {return Dark?Color.FromArgb(31,38,47):Color.White;}}
        internal static Color Field {get {return Dark?Color.FromArgb(36,45,56):Color.White;}}
        internal static Color Canvas {get {return Dark?Color.FromArgb(12,17,23):Color.FromArgb(224,230,234);}}
        internal static Color Line {get {return Dark?Color.FromArgb(65,79,94):Color.FromArgb(220,228,232);}}
        internal static Color Hover {get {return Dark?Color.FromArgb(45,68,69):Color.FromArgb(233,243,240);}}
        internal static Color Pressed {get {return Dark?Color.FromArgb(45,88,78):Color.FromArgb(196,222,214);}}
        internal static Color ButtonFill {get {return Dark?Color.FromArgb(42,51,63):Color.FromArgb(240,244,247);}}
        internal static Color ButtonBorder {get {return Dark?Color.FromArgb(98,117,133):Color.FromArgb(166,183,193);}}
        internal static Color Error {get {return Dark?Color.FromArgb(255,145,145):Color.Firebrick;}}
        internal static void SetDark(bool value) {if(Dark==value)return;Dark=value;if(Changed!=null)Changed(null,EventArgs.Empty);}
        internal static Label Label(string text,int x,int y,int w,int h,float size,Color color) {
            return new Label {Text=L.T(text),Location=new Point(x,y),Size=new Size(w,h),Font=new Font("Yu Gothic UI",size),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,Tag=color==Muted?ThemeRole.Muted:color==Accent?ThemeRole.Accent:ThemeRole.Default};
        }
        internal static Button Button(string text,int x,int y,int w,int h) {
            var button=new Button {Text=L.T(text),Location=new Point(x,y),Size=new Size(w,h),FlatStyle=FlatStyle.Flat,BackColor=Surface,ForeColor=Ink,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
            button.FlatAppearance.BorderColor=Line;button.FlatAppearance.MouseOverBackColor=Hover;button.FlatAppearance.MouseDownBackColor=Pressed;return button;
        }
        internal static void PrimaryButton(Button button) {button.Tag=ThemeRole.Primary;ApplyTree(button);}
        internal static void ApplyTree(Control control) {
            if(control.IsDisposed)return;
            var role=control.Tag is ThemeRole?(ThemeRole)control.Tag:ThemeRole.Default;
            control.ForeColor=role==ThemeRole.Muted?Muted:role==ThemeRole.Accent?Accent:Ink;
            if(control is Form||control is TabPage||control is TabControl)control.BackColor=Paper;
            else if(role==ThemeRole.Canvas)control.BackColor=Canvas;
            else if(role==ThemeRole.Surface||role==ThemeRole.Example)control.BackColor=Surface;
            else if(control is Label||control is PictureBox)control.BackColor=Color.Transparent;
            else if(control is TextBoxBase||control is ComboBox||control is NumericUpDown)control.BackColor=Field;
            else control.BackColor=control.Parent==null?Paper:control.Parent.BackColor;
            var button=control as Button;
            if(button!=null&&!(button is CaptureButton)) {
                button.UseVisualStyleBackColor=false;
                button.BackColor=role==ThemeRole.Primary?Primary:role==ThemeRole.Toolbar?ButtonFill:Surface;
                button.ForeColor=role==ThemeRole.Primary?Color.White:Ink;
                button.FlatAppearance.BorderColor=role==ThemeRole.Primary?Primary:role==ThemeRole.Toolbar?ButtonBorder:Line;
                button.FlatAppearance.MouseOverBackColor=role==ThemeRole.Primary?Color.FromArgb(0,139,115):Hover;
                button.FlatAppearance.MouseDownBackColor=role==ThemeRole.Primary?Color.FromArgb(0,94,78):Pressed;
            }
            var page=control as TabPage;if(page!=null)page.UseVisualStyleBackColor=false;
            var link=control as LinkLabel;
            if(link!=null) {link.LinkColor=Accent;link.ActiveLinkColor=Ink;link.VisitedLinkColor=Accent;link.DisabledLinkColor=Muted;}
            if(control.IsHandleCreated&&(control is ComboBox||control is TextBoxBase||control is ListBox))SetWindowTheme(control.Handle,Dark?"DarkMode_Explorer":null,null);
            foreach(Control child in control.Controls)ApplyTree(child);
            control.Invalidate();
        }
        internal static void ApplyFrame(Form form) {
            if(!form.IsHandleCreated)return;
            int enabled=Dark?1:0;if(DwmSetWindowAttribute(form.Handle,20,ref enabled,4)!=0)DwmSetWindowAttribute(form.Handle,19,ref enabled,4);
            SetWindowPos(form.Handle,IntPtr.Zero,0,0,0,0,0x0037);
        }
        internal static void ApplyMenu(ToolStrip menu) {
            menu.BackColor=Surface;menu.ForeColor=Ink;menu.Renderer=new ToolStripProfessionalRenderer(new MenuColors());
            foreach(ToolStripItem item in menu.Items) {
                item.ForeColor=Ink;
                // Hosted fields can sit in the overflow menu or be hidden when the form
                // is themed. Style the actual controls, including their text editors.
                var host=item as ToolStripControlHost;
                if(host!=null)ApplyTree(host.Control);
            }
        }
        sealed class MenuColors : ProfessionalColorTable {
            public override Color ToolStripGradientBegin {get {return Surface;}}
            public override Color ToolStripGradientMiddle {get {return Surface;}}
            public override Color ToolStripGradientEnd {get {return Surface;}}
            public override Color ButtonCheckedGradientBegin {get {return Pressed;}}
            public override Color ButtonCheckedGradientMiddle {get {return Pressed;}}
            public override Color ButtonCheckedGradientEnd {get {return Pressed;}}
            public override Color ToolStripDropDownBackground {get {return Surface;}}
            public override Color ImageMarginGradientBegin {get {return Surface;}}
            public override Color ImageMarginGradientMiddle {get {return Surface;}}
            public override Color ImageMarginGradientEnd {get {return Surface;}}
            public override Color MenuItemSelected {get {return Hover;}}
            public override Color MenuItemBorder {get {return Line;}}
            public override Color MenuBorder {get {return Line;}}
            public override Color SeparatorDark {get {return Line;}}
            public override Color SeparatorLight {get {return Surface;}}
        }
        [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]static extern int SetWindowTheme(IntPtr handle,string app,string ids);
        [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int width,int height,uint flags);
    }
    internal class ThemedForm : Form {
        protected ThemedForm() {Theme.Changed+=OnThemeChanged;L.Changed+=OnLanguageChanged;}
        void OnThemeChanged(object sender,EventArgs e) {if(!IsDisposed)RefreshTheme();}
        void OnLanguageChanged(object sender,EventArgs e) {if(!IsDisposed)RefreshLanguage();}
        protected virtual void RefreshLanguage() {L.ApplyTree(this);}
        protected virtual void RefreshTheme() {Theme.ApplyTree(this);Theme.ApplyFrame(this);}
        protected override void OnHandleCreated(EventArgs e) {base.OnHandleCreated(e);Theme.ApplyTree(this);Theme.ApplyFrame(this);L.ApplyTree(this);}
        protected override void Dispose(bool disposing) {if(disposing) {Theme.Changed-=OnThemeChanged;L.Changed-=OnLanguageChanged;}base.Dispose(disposing);}
    }
    internal sealed class ThemedComboBox : ComboBox {
        internal ThemedComboBox() {DrawMode=DrawMode.OwnerDrawFixed;FlatStyle=FlatStyle.Flat;}
        protected override void OnFontChanged(EventArgs e) {base.OnFontChanged(e);ItemHeight=Math.Max(18,Font.Height+3);}
        protected override void OnDrawItem(DrawItemEventArgs e) {
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var brush=new SolidBrush(selected?Theme.Hover:Theme.Field))e.Graphics.FillRectangle(brush,e.Bounds);
            string text=e.Index>=0&&e.Index<Items.Count?GetItemText(Items[e.Index]):Text;
            TextRenderer.DrawText(e.Graphics,text,Font,new Rectangle(e.Bounds.X+3,e.Bounds.Y,e.Bounds.Width-6,e.Bounds.Height),Enabled?Theme.Ink:Theme.Muted,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
    }
    internal sealed class ThemedTabControl : TabControl {
        internal ThemedTabControl() {SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Theme.Paper);
            for(int i=0;i<TabCount;i++) {
                Rectangle rect=GetTabRect(i);bool selected=i==SelectedIndex;
                using(var brush=new SolidBrush(selected?Theme.Surface:Theme.Paper))e.Graphics.FillRectangle(brush,rect);
                using(var pen=new Pen(selected?Theme.Accent:Theme.Line))e.Graphics.DrawLine(pen,rect.Left,rect.Bottom-1,rect.Right,rect.Bottom-1);
                TextRenderer.DrawText(e.Graphics,TabPages[i].Text,Font,rect,Theme.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
            }
        }
        protected override void OnSelectedIndexChanged(EventArgs e) {base.OnSelectedIndexChanged(e);Invalidate();}
    }
}
