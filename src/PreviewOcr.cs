using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed partial class PreviewForm {
        ToolStripDropDownButton ocrButton;
        bool ocrSelecting;

        void InitializeOcr() {
            ocrButton=new ToolStripDropDownButton(L.T("文字を読み取る")) {Name="OcrButton",DisplayStyle=ToolStripItemDisplayStyle.Text};
            ocrButton.DropDownItems.Add(L.T("画像全体を読み取る"),null,delegate {
                StopOcrSelection();if(image!=null)ShowOcr(new Rectangle(Point.Empty,image.Size));
            });
            ocrButton.DropDownItems.Add(L.T("範囲を選んで読み取る"),null,delegate {
                CancelDraft();ocrSelecting=true;RefreshDrawingState();
            });
            drawingBar.Items.Add(ocrButton);
        }

        void StopOcrSelection() {
            if(!ocrSelecting)return;
            ocrSelecting=false;CancelDraft();RefreshDrawingState();
        }

        void ReadOcrSelection() {
            var area=Draft().CropBounds(image.Size);
            CancelDraft();
            if(area.Width==0||area.Height==0)return;
            StopOcrSelection();ShowOcr(area);
        }

        void ShowOcr(Rectangle area) {
            if(EditorAvailable!=null&&!EditorAvailable())return;
            if(ModalDialogChanged!=null)ModalDialogChanged(true);
            try {
                using(var selection=image.Clone(area,PixelFormat.Format32bppArgb))
                using(var result=new OcrResultForm(selection))result.ShowDialog(this);
            }finally {if(ModalDialogChanged!=null)ModalDialogChanged(false);}
        }
    }

    internal sealed class OcrResultForm : ThemedForm {
        readonly Bitmap image;
        readonly ComboBox language;
        readonly TextBox result;
        readonly Label status;
        readonly Button read,copy,close;
        bool reading;

        internal OcrResultForm(Bitmap image) {
            this.image=image;
            Text=L.T("文字の読み取り結果");ClientSize=new Size(560,344);MinimumSize=new Size(470,290);
            Font=new Font("Yu Gothic UI",10);StartPosition=FormStartPosition.CenterParent;
            MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
            Controls.Add(Theme.Label("読み取り言語",16,15,112,30,10,Theme.Ink));
            language=new ThemedComboBox {Name="OcrLanguage",DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(133,17),Size=new Size(123,28),AccessibleName=L.T("読み取り言語")};
            language.Items.AddRange(new object[]{"日本語","English"});language.SelectedIndex=L.Language=="en"?1:0;Controls.Add(language);
            read=Theme.Button("読み取る",268,15,124,32);read.Name="ReadOcrAgain";read.Click+=Read;Controls.Add(read);
            result=new TextBox {Name="OcrResultText",AccessibleName=L.T("文字の読み取り結果"),Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,Location=new Point(16,59),Size=new Size(528,197),Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right};
            Controls.Add(result);
            status=Theme.Label("",16,260,528,40,9,Theme.Muted);status.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;Controls.Add(status);
            copy=Theme.Button("全文をコピー",300,304,128,30);copy.Name="CopyOcrText";copy.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;copy.Enabled=false;
            copy.Click+=delegate {
                try {Clipboard.SetText(result.Text);status.Text=L.T("文字をコピーしました。");}
                catch(ExternalException) {status.Text=L.T("文字をコピーできませんでした。もう一度お試しください。");}
            };Theme.PrimaryButton(copy);Controls.Add(copy);
            result.TextChanged+=delegate {copy.Enabled=!reading&&result.TextLength>0;};
            close=Theme.Button("閉じる",436,304,108,30);close.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;close.DialogResult=DialogResult.Cancel;Controls.Add(close);CancelButton=close;
            Shown+=Read;
            FormClosing+=delegate(object sender,FormClosingEventArgs e) {if(reading&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
            RefreshTheme();RefreshLanguage();
        }

        async void Read(object sender,EventArgs e) {
            if(reading)return;
            reading=true;read.Enabled=language.Enabled=copy.Enabled=close.Enabled=false;result.ReadOnly=true;
            status.Text=L.T("文字を読み取っています…");
            string code=language.SelectedIndex==0?"jpn":"eng";
            try {
                string text=await Task.Run(()=>OcrEngine.Read(image,code));
                if(IsDisposed)return;
                result.Text=text;
                status.Text=text.Length==0?L.T("文字が見つかりませんでした。"):L.T("読み取った文字を修正したり、コピーしたりできます。");
                result.Focus();result.SelectionStart=0;
            }catch(Exception ex) {
                if(!IsDisposed)status.Text=ex.Message;
            }finally {
                reading=false;
                if(!IsDisposed) {read.Enabled=language.Enabled=close.Enabled=true;result.ReadOnly=false;copy.Enabled=result.TextLength>0;}
            }
        }
    }
}
