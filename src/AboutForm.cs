using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed class AboutForm : ThemedForm {
        readonly Label version;
        readonly LinkLabel repository;
        readonly Action<string> navigate;
        readonly Func<bool> hasUnsaved;
        readonly Button checkUpdate,terms,notices,close;
        bool updating;
        internal bool RestartForUpdate {get;private set;}
        internal AboutForm(Action<string> navigate=null,Func<bool> hasUnsaved=null) {
            this.navigate=navigate??delegate(string url) {Process.Start(new ProcessStartInfo(url) {UseShellExecute=true});};
            this.hasUnsaved=hasUnsaved;
            ClientSize=new Size(440,282);Font=new Font("Yu Gothic UI",10);
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
            ShowInTaskbar=false;ShowIcon=false;StartPosition=FormStartPosition.CenterParent;
            Controls.Add(Theme.Label("ToruSnap",24,20,392,44,24,Theme.Ink));
            version=Theme.Label("",24,75,392,30,12,Theme.Accent);Controls.Add(version);
            Controls.Add(Theme.Label("Windows向けスクリーンショットツール",24,116,392,44,10,Theme.Muted));
            repository=new LinkLabel {Name="RepositoryLink",Text="github.com/keyya/torusnap",Location=new Point(24,158),Size=new Size(392,26),TextAlign=ContentAlignment.MiddleLeft,LinkBehavior=LinkBehavior.AlwaysUnderline,AccessibleName=L.T("ToruSnap の GitHub")};
            repository.Links.Add(0,repository.Text.Length,AppInfo.RepositoryUrl);repository.LinkClicked+=OpenRepository;Controls.Add(repository);
            terms=Theme.Button("利用条件",24,191,185,32);terms.Name="TermsButton";
            terms.Click+=delegate {
                using(var dialog=new LicenseTextForm(thirdParty:false))dialog.ShowDialog(this);
            };
            Controls.Add(terms);
            notices=Theme.Button("第三者ライセンス",219,191,197,32);notices.Name="ThirdPartyNoticesButton";
            notices.Click+=delegate {
                using(var dialog=new LicenseTextForm(thirdParty:true))dialog.ShowDialog(this);
            };
            Controls.Add(notices);
            checkUpdate=Theme.Button("アップデートを確認",24,233,185,32);
            checkUpdate.Click+=CheckUpdate;Controls.Add(checkUpdate);
            close=Theme.Button("閉じる",300,233,116,32);close.DialogResult=DialogResult.OK;Controls.Add(close);
            AcceptButton=close;CancelButton=close;
            RefreshTheme();RefreshLanguage();
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            base.OnFormClosing(e);
            if(updating && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
        }
        async void CheckUpdate(object sender,EventArgs e) {
            updating=true;
            checkUpdate.Enabled=terms.Enabled=notices.Enabled=close.Enabled=false;
            checkUpdate.Text=L.T("確認中…");
            string helper=null;
            try {
                var offer=await Task.Run(() => AppUpdate.Check());
                if(offer==null) {
                    MessageBox.Show(this,L.T("利用できるアップデートはありません。"),"ToruSnap");
                    return;
                }
                string notes=offer.Notes;
                if(notes.Length>1600)notes=notes.Substring(0,1600)+"…";
                string message=L.F("v{0} から v{1} に更新しますか？", AppInfo.Version, offer.Version);
                if(hasUnsaved!=null&&hasUnsaved())
                    message+="\n\n"+L.T("未保存の画像は再起動で消えます。保存する場合は「いいえ」を選んでください。");
                if(notes.Length>0)message+="\n\n"+notes;
                if(MessageBox.Show(this,message,"ToruSnap",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                    return;
                checkUpdate.Text=L.T("ダウンロード中…");
                string target=Application.ExecutablePath;
                helper=await Task.Run(() => AppUpdate.Prepare(offer,target));
                AppUpdate.StartHelper(helper,target);
                RestartForUpdate=true;
            } catch(Exception ex) {
                if(helper!=null)AppUpdate.CleanPreparation(Path.GetDirectoryName(helper));
                MessageBox.Show(this,L.T("更新できませんでした。")+"\n"+ex.Message,"ToruSnap",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            } finally {
                updating=false;
                checkUpdate.Enabled=terms.Enabled=notices.Enabled=close.Enabled=true;
                checkUpdate.Text=L.T("アップデートを確認");
            }
            if(RestartForUpdate)Close();
        }
        void OpenRepository(object sender,LinkLabelLinkClickedEventArgs e) {
            try {navigate((string)e.Link.LinkData);repository.LinkVisited=true;}
            catch(Exception ex) {MessageBox.Show(this,L.T("リンクを開けませんでした。\n")+ex.Message,"ToruSnap",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        protected override void RefreshLanguage() {
            base.RefreshLanguage();Text=AppInfo.WindowTitle(L.T("ToruSnap のバージョン情報"));
            if(version!=null)version.Text=L.F("バージョン {0}",AppInfo.Version);
        }
    }
}
