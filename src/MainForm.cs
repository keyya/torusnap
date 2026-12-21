using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed class MainForm : ThemedForm {
        readonly Settings settings;
        readonly NotifyIcon tray;
        readonly Label status, destination, recentInfo;
        readonly PictureBox thumbnail;
        readonly ComboBox delay;
        readonly List<Button> captureButtons=new List<Button>();
        readonly ToolStripMenuItem[] captureMenu=new ToolStripMenuItem[4];
        readonly ToolTip shortcutTips=new ToolTip();
        readonly Button appearanceToggle;
        readonly Button repeatRegionButton;
        bool hideFirstShow;
        PreviewForm preview;
        readonly CaptureHistory history=new CaptureHistory(CaptureHistory.DefaultLimit);
        readonly ComboBox historySelector;
        CaptureEntry selectedCapture;
        bool busy, exiting, cancel, editingSettings, refreshingLanguage, refreshingHistory;
        readonly bool[] registered = new bool[4];
        internal MainForm(Settings value,bool startInTray=false) {
            settings=value;history.SetLimit(value.HistoryLimit);L.SetLanguage(value.Language);hideFirstShow=startInTray;Theme.SetDark(value.DarkMode);Text=AppInfo.WindowTitle("ToruSnap");ClientSize=new Size(680,543);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;Font=new Font("Yu Gothic UI",10);BackColor=Theme.Paper;ForeColor=Theme.Ink;KeyPreview=true;ShowInTaskbar=!startInTray;
            Icon=MakeIcon();
            Controls.Add(Theme.Label("ToruSnap",26,19,230,42,25,Theme.Ink));
            var aboutButton=Theme.Button("バージョン情報",278,30,120,34);aboutButton.Name="AboutButton";aboutButton.Click+=delegate {ShowAbout();};Controls.Add(aboutButton);
            appearanceToggle=Theme.Button(L.T("ダークモード"),410,30,130,34);appearanceToggle.Click+=delegate {ToggleTheme();};Controls.Add(appearanceToggle);
            var settingsButton=Theme.Button(L.T("設定"),552,30,100,34);settingsButton.Click+=delegate {ShowSettings();};Controls.Add(settingsButton);
            AddCapture(L.T("範囲を選択"),L.T("枠を調整して撮影"),settings.RegionHotkey.DisplayName,0,28);
            AddCapture(L.T("全画面"),L.T("すべてのモニター"),settings.FullscreenHotkey.DisplayName,1,240);
            AddCapture(L.T("ウィンドウ"),L.T("クリックして選択"),settings.WindowHotkey.DisplayName,2,452);
            Controls.Add(Theme.Label(L.T("撮影までの待ち時間"),28,256,172,30,10,Theme.Muted));
            delay=new ThemedComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(198,257),Size=new Size(93,29)};delay.Items.AddRange(new object[]{L.T("なし"),L.T("1 秒"),L.T("2 秒"),L.T("3 秒"),L.T("4 秒"),L.T("5 秒"),L.T("6 秒"),L.T("7 秒"),L.T("8 秒"),L.T("9 秒"),L.T("10 秒")});delay.SelectedIndex=settings.Delay;delay.SelectedIndexChanged+=delegate {if(refreshingLanguage)return;settings.Delay=delay.SelectedIndex;try {settings.Save(Settings.FilePath);}catch(Exception ex) {status.Text=L.T("設定保存に失敗: ")+ex.Message;}};Controls.Add(delay);
            var folder=Theme.Button(L.T("保存フォルダーを開く"),452,254,200,34);folder.Click+=delegate {OpenFolder();};Controls.Add(folder);
            repeatRegionButton=Theme.Button(L.T("前回の範囲"),303,254,137,34);repeatRegionButton.Name="RepeatRegionButton";repeatRegionButton.Click+=async delegate {await Take(3);};Controls.Add(repeatRegionButton);
            Controls.Add(Theme.Label(L.T("最近のスクリーンショット"),28,305,500,28,11,Theme.Ink));
            var recent=new Panel {Location=new Point(28,341),Size=new Size(624,125),BackColor=Theme.Surface,Tag=ThemeRole.Surface};Controls.Add(recent);
            thumbnail=new PictureBox {Location=new Point(10,10),Size=new Size(163,105),SizeMode=PictureBoxSizeMode.Zoom,Tag=ThemeRole.Canvas,Cursor=Cursors.Hand};thumbnail.Click+=delegate {ShowPreview();};recent.Controls.Add(thumbnail);
            historySelector=new ThemedComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(188,10),Size=new Size(420,28),DropDownWidth=520,MaxDropDownItems=8,AccessibleName=L.T("撮影履歴")};recent.Controls.Add(historySelector);
            historySelector.SelectedIndexChanged+=delegate {if(!refreshingHistory&&!busy)SelectCapture(historySelector.SelectedItem as CaptureEntry);};
            recentInfo=Theme.Label(L.T("まだ撮影していません"),188,44,420,28,10,Theme.Muted);recentInfo.AutoEllipsis=true;recent.Controls.Add(recentInfo);
            var view=Theme.Button(L.T("プレビューを開く"),188,80,156,30);view.Click+=delegate {ShowPreview();};recent.Controls.Add(view);
            destination=Theme.Label("",28,475,624,23,9,Theme.Muted);destination.AutoEllipsis=true;Controls.Add(destination);
            status=Theme.Label(L.T("準備できました"),28,507,624,25,9,Theme.Accent);Controls.Add(status);UpdateDestination();
            var menu=new ContextMenuStrip();menu.Items.Add(L.T("ToruSnap を表示"),null,delegate {Restore();});menu.Items.Add(new ToolStripSeparator());
            captureMenu[0]=(ToolStripMenuItem)menu.Items.Add(L.T("範囲を選択"),null,async delegate {await Take(0);});captureMenu[1]=(ToolStripMenuItem)menu.Items.Add(L.T("全画面"),null,async delegate {await Take(1);});captureMenu[2]=(ToolStripMenuItem)menu.Items.Add(L.T("ウィンドウ"),null,async delegate {await Take(2);});
            captureMenu[3]=(ToolStripMenuItem)menu.Items.Add(L.T("前回の範囲"),null,async delegate {await Take(3);});menu.Items.Add(new ToolStripSeparator());
            var aboutMenu=menu.Items.Add(L.T("バージョン情報"),null,delegate {ShowAbout();});aboutMenu.Name="AboutMenuItem";
            menu.Items.Add(L.T("終了"),null,delegate {exiting=true;Close();});
            tray=new NotifyIcon {Icon=Icon,Text="ToruSnap",ContextMenuStrip=menu,Visible=true};tray.DoubleClick+=delegate {Restore();};
            FormClosing+=OnClosing;
            KeyDown+=delegate(object sender,KeyEventArgs e) {if(e.KeyCode==Keys.Escape && busy)cancel=true;};
            UpdateShortcutLabels();
            RefreshTheme();
            RefreshLanguage();
        }
        protected override void SetVisibleCore(bool value) {if(value&&hideFirstShow) {hideFirstShow=false;CreateHandle();base.SetVisibleCore(false);return;}base.SetVisibleCore(value);}
        protected override void Dispose(bool disposing) {
            if(disposing) {
                UnregisterKeys();if(tray!=null)tray.Dispose();shortcutTips.Dispose();
                if(preview!=null)preview.Dispose();if(thumbnail!=null)thumbnail.Image=null;
                history.Dispose();if(Icon!=null)Icon.Dispose();
            }
            base.Dispose(disposing);
        }
        protected override void RefreshTheme() {base.RefreshTheme();if(appearanceToggle!=null)appearanceToggle.Text=Theme.Dark?L.T("ライトモード"):L.T("ダークモード");if(tray!=null)Theme.ApplyMenu(tray.ContextMenuStrip);}
        protected override void RefreshLanguage() {
            base.RefreshLanguage();
            if(delay!=null) {
                refreshingLanguage=true;delay.BeginUpdate();
                try {delay.Items.Clear();for(int i=0;i<=10;i++)delay.Items.Add(i==0?L.T("なし"):L.T(i+" 秒"));delay.SelectedIndex=settings.Delay;}
                finally {delay.EndUpdate();refreshingLanguage=false;}
            }
            if(tray!=null)L.ApplyMenu(tray.ContextMenuStrip);
            UpdateShortcutLabels();
            if(destination!=null)UpdateDestination();
            if(historySelector!=null) {RefreshHistorySelector();UpdateRecentInfo();}
            if(status!=null)status.Text=settings.Hotkeys?L.T("準備できました"):L.T("準備できました  ·  ショートカットは無効");
            if(appearanceToggle!=null)appearanceToggle.Text=Theme.Dark?L.T("ライトモード"):L.T("ダークモード");
        }
        void UpdateRecentInfo() {
            thumbnail.Image=null;thumbnail.Image=selectedCapture==null?null:selectedCapture.Thumbnail();
            recentInfo.Text=selectedCapture==null?L.T("まだ撮影していません"):!selectedCapture.IsSaved?L.T("プレビューから保存できます"):Path.GetFileName(selectedCapture.SavedPath);
            shortcutTips.SetToolTip(recentInfo,selectedCapture==null?recentInfo.Text:selectedCapture.SavedPath??recentInfo.Text);
        }
        void RefreshHistorySelector() {
            if(selectedCapture==null||!history.Items.Contains(selectedCapture))selectedCapture=history.Items.Count==0?null:history.Items[0];
            refreshingHistory=true;historySelector.BeginUpdate();
            try {
                historySelector.Items.Clear();foreach(var entry in history.Items)historySelector.Items.Add(entry);
                if(selectedCapture!=null)historySelector.SelectedItem=selectedCapture;
                else {historySelector.Items.Add(L.T("履歴はまだありません"));historySelector.SelectedIndex=0;}
                historySelector.Enabled=!busy&&selectedCapture!=null;
            }finally {historySelector.EndUpdate();refreshingHistory=false;}
            if(preview!=null&&!preview.IsDisposed)preview.SetHistory(history.Items,selectedCapture);
        }
        void SelectCapture(CaptureEntry entry) {
            if(entry==null||!history.Items.Contains(entry))return;
            selectedCapture=entry;RefreshHistorySelector();UpdateRecentInfo();
            if(preview!=null&&!preview.IsDisposed&&preview.Visible)ShowPreview();
        }
        void ApplyHistoryLimit() {
            var before=selectedCapture;thumbnail.Image=null;history.SetLimit(settings.HistoryLimit);
            RefreshHistorySelector();UpdateRecentInfo();
            if(before!=selectedCapture&&preview!=null&&!preview.IsDisposed&&preview.Visible)ShowPreview();
        }
        // This method takes ownership of the supplied bitmap.
        internal void RememberCapture(Bitmap image,string path,DateTime takenAt) {
            thumbnail.Image=null;
            try {selectedCapture=history.Add(image,path,takenAt);}catch {image.Dispose();throw;}
            RefreshHistorySelector();UpdateRecentInfo();
        }
        void ToggleTheme() {
            bool previous=settings.DarkMode;settings.DarkMode=!previous;
            try {settings.Save(Settings.FilePath);Theme.SetDark(settings.DarkMode);}
            catch(Exception ex) {settings.DarkMode=previous;MessageBox.Show(this,L.T("表示設定を保存できませんでした。\n")+ex.Message,"ToruSnap");}
        }
        static Icon MakeIcon() {
            using(var bitmap=new Bitmap(32,32)) using(var g=Graphics.FromImage(bitmap)) {
                g.Clear(Theme.Primary);using(var pen=new Pen(Color.White,2)) {g.DrawRectangle(pen,7,8,18,14);g.DrawLine(pen,12,25,20,25);}IntPtr handle=bitmap.GetHicon();try {return (Icon)Icon.FromHandle(handle).Clone();}finally {DestroyIcon(handle);}
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
        void AddCapture(string name,string subtitle,string key,int kind,int x) {var b=new CaptureButton(name,subtitle,key,kind) {Location=new Point(x,83),Size=new Size(200,155)};b.Click+=async delegate {await Take(kind);};Controls.Add(b);captureButtons.Add(b);}
        void UpdateDestination() {destination.Text=(settings.AutoSave?L.T("保存先: ")+settings.Folder:L.T("ファイルの自動保存: オフ"))+"  ·  "+settings.Format;}
        void ShowSettings() {
            if(busy||editingSettings)return;
            editingSettings=true;UnregisterKeys();
            try {using(var form=new SettingsForm(settings,delegate(Settings value) {return HotkeyRegistration.Probe(Handle,value);}))if(form.ShowDialog(this)==DialogResult.OK) {UpdateDestination();ApplyHistoryLimit();}}
            finally {editingSettings=false;RegisterKeys();}
        }
        void ShowAbout() {
            if(busy||editingSettings)return;
            editingSettings=true;UnregisterKeys();
            bool restart=false;
            var activePreview=preview!=null&&!preview.IsDisposed&&preview.Visible?preview:null;
            bool previewEnabled=activePreview!=null&&activePreview.Enabled;
            try {
                using(var form=new AboutForm(hasUnsaved:delegate {
                    foreach(var entry in history.Items)if(!entry.IsSaved)return true;
                    return false;
                })) {
                    form.TopMost=activePreview!=null&&activePreview.TopMost;
                    if(activePreview!=null)activePreview.Enabled=false;
                    form.ShowDialog(this);
                    restart=form.RestartForUpdate;
                }
            }finally {
                if(activePreview!=null&&!activePreview.IsDisposed)activePreview.Enabled=previewEnabled;
                editingSettings=false;
                if(!restart)RegisterKeys();
            }
            if(restart) {exiting=true;Close();}
        }
        void UpdateShortcutLabels() {
            var bindings=settings.GetHotkeys();
            for(int i=0;i<bindings.Length;i++) {
                string label=settings.Hotkeys&&bindings[i].Enabled?bindings[i].DisplayName:L.T("ショートカットなし");
                if(i<captureButtons.Count) {((CaptureButton)captureButtons[i]).SetShortcut(label);shortcutTips.SetToolTip(captureButtons[i],label);}
                else if(repeatRegionButton!=null)shortcutTips.SetToolTip(repeatRegionButton,L.T("前回と同じ範囲を撮影します。")+"\n"+label);
                if(captureMenu[i]!=null)captureMenu[i].ShortcutKeyDisplayString=settings.Hotkeys&&bindings[i].Enabled?bindings[i].DisplayName:"";
            }
        }
        protected override void OnHandleCreated(EventArgs e) {base.OnHandleCreated(e);RegisterKeys();}
        protected override void OnHandleDestroyed(EventArgs e) {UnregisterKeys();base.OnHandleDestroyed(e);}
        void RegisterKeys(bool showReady=true) {
            if(!IsHandleCreated)return;UnregisterKeys();UpdateShortcutLabels();
            if(!settings.Hotkeys) {if(status!=null&&showReady)status.Text=L.T("準備できました  ·  ショートカットは無効");return;}
            var failed=new List<string>();var bindings=settings.GetHotkeys();
            for(int i=0;i<bindings.Length;i++) {if(!bindings[i].Enabled)continue;registered[i]=Native.RegisterHotKey(Handle,4100+i,bindings[i].RegistrationModifiers,(uint)bindings[i].Key);if(!registered[i])failed.Add(HotkeyBinding.ActionName(i)+": "+bindings[i].DisplayName);}
            if(status!=null) {if(failed.Count>0)status.Text=L.T("登録できないキー: ")+String.Join(" / ",failed.ToArray())+L.T("（ボタンから撮影できます）");else if(showReady)status.Text=L.T("準備できました  ·  ショートカット設定を反映しました");shortcutTips.SetToolTip(status,status.Text);}
        }
        void UnregisterKeys() {if(!IsHandleCreated)return;for(int i=0;i<registered.Length;i++) if(registered[i]) {Native.UnregisterHotKey(Handle,4100+i);registered[i]=false;}}
        protected override void WndProc(ref Message message) {
            if(message.Msg==0x0312) {
                int kind=message.WParam.ToInt32()-4100;
                if(kind>=0&&kind<registered.Length) {
                    var binding=settings.GetHotkeys()[kind];long packed=message.LParam.ToInt64();
                    if(!editingSettings&&settings.Hotkeys&&binding.Enabled&&registered[kind]&&binding.Key==(int)((packed>>16)&0xffff)&&binding.Modifiers==(int)(packed&15))BeginInvoke(new Action(async delegate {if(!editingSettings)await Take(kind);}));
                    return;
                }
            }
            base.WndProc(ref message);
        }
        void Restore() {ShowInTaskbar=true;Show();WindowState=FormWindowState.Normal;Activate();}
        void OpenFolder() {try {Directory.CreateDirectory(settings.Folder);Process.Start(new ProcessStartInfo("explorer.exe", "\""+settings.Folder+"\"") {UseShellExecute=true});}catch(Exception ex) {MessageBox.Show(this,ex.Message,L.T("フォルダーを開けませんでした"));}}
        void OnClosing(object sender,FormClosingEventArgs e) {
            if(e.CloseReason==CloseReason.UserClosing&&!exiting) {
                if(busy) {cancel=true;e.Cancel=true;return;}
                if(settings.Tray) {e.Cancel=true;Hide();tray.ShowBalloonTip(2000,"ToruSnap",L.T("タスクトレイから撮影できます。終了はトレイの右クリックから。"),ToolTipIcon.Info);}
            }
        }
        async Task Take(int kind) {
            if(busy||editingSettings)return;busy=true;UnregisterKeys();cancel=false;foreach(var button in captureButtons)button.Enabled=false;repeatRegionButton.Enabled=false;
            historySelector.Enabled=false;
            bool restore=Visible&&WindowState!=FormWindowState.Minimized;
            bool previewWasVisible=preview!=null&&!preview.IsDisposed&&preview.Visible;
            bool captureCompleted=false;
            Bitmap captured=null;
            try {
                for(int seconds=settings.Delay;seconds>0;seconds--) {status.Text=seconds+L.T(" 秒後に撮影します  ·  Esc でキャンセル");await Task.Delay(1000);if(cancel)return;}
                if(cancel)return;Hide();if(previewWasVisible)preview.Hide();await Task.Delay(240);
                Rectangle bounds=SystemInformation.VirtualScreen;
                DateTime capturedAt=DateTime.Now;
                Rectangle confirmedRegion=Rectangle.Empty;
                if(kind==3&&ToruSnap.Capture.ValidRegion(settings.LastRegion,bounds)&&Array.Exists(Screen.AllScreens,delegate(Screen screen) {return screen.Bounds.IntersectsWith(settings.LastRegion);}))
                    captured=ToruSnap.Capture.Desktop(settings.LastRegion,settings.IncludeCursor);
                else {
                    if(kind==3)status.Text=L.T("撮影範囲が未登録または画面の外にあるため、範囲を選択してください。");
                    using(var desktop=ToruSnap.Capture.Desktop(bounds,settings.IncludeCursor)) {
                        if(kind==1)captured=(Bitmap)desktop.Clone();
                        else using(var overlay=new CaptureOverlay(desktop,bounds,kind==2)) {
                            if(overlay.ShowDialog()==DialogResult.OK) {captured=overlay.Result;if(kind!=2)confirmedRegion=overlay.ConfirmedRegion;}
                        }
                    }
                }
                if(captured==null) {status.Text=L.T("撮影をキャンセルしました");return;}
                var warnings=new List<string>();string savedPath=null;
                if(!confirmedRegion.IsEmpty&&confirmedRegion!=settings.LastRegion) {
                    settings.LastRegion=confirmedRegion;
                    try {settings.Save(Settings.FilePath);}catch(Exception ex) {warnings.Add(L.T("撮影範囲の保存: ")+ex.Message);}
                }
                if(settings.AutoSave)try {savedPath=ToruSnap.Capture.Save(captured,settings,capturedAt);}catch(Exception ex) {warnings.Add(L.T("ファイル保存: ")+ex.Message);}
                bool copied=false;
                if(settings.Copy) {
                    for(int attempt=0;attempt<4;attempt++) {
                        try {Clipboard.SetImage(captured);copied=true;break;}
                        catch(System.Runtime.InteropServices.ExternalException) { }
                        catch(Exception ex) {warnings.Add(L.T("コピー: ")+ex.Message);break;}
                        await Task.Delay(100);
                    }
                    if(!copied)warnings.Add(L.T("クリップボードにコピーできませんでした。プレビューから再試行できます。"));
                }
                var retained=captured;captured=null;RememberCapture(retained,savedPath,capturedAt);
                if(savedPath!=null)selectedCapture.SuggestedSaveName=ToruSnap.Capture.FileName(settings,capturedAt);
                captureCompleted=true;
                UpdateRecentInfo();
                status.Text=(savedPath==null?L.T("撮影しました"):L.T("保存しました"))+(copied?L.T("  ·  クリップボードにコピー済み"):"");
                if(restore)Restore();if(settings.ShowPreview)ShowPreview();
                if(warnings.Count>0)MessageBox.Show(preview!=null&&preview.Visible?(IWin32Window)preview:this,String.Join("\n",warnings.ToArray()),L.T("撮影できましたが一部の処理に失敗しました"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
            } catch(Exception ex) {if(restore)Restore();MessageBox.Show(this,L.T("撮影できませんでした。\n")+ex.Message,"ToruSnap",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally {
                if(captured!=null)captured.Dispose();busy=false;foreach(var button in captureButtons)button.Enabled=true;repeatRegionButton.Enabled=true;
                historySelector.Enabled=history.Items.Count>0;
                if(restore&&!Visible)Restore();
                if(!captureCompleted&&previewWasVisible&&preview!=null&&!preview.IsDisposed&&!preview.Visible)preview.Show();
                if(cancel)status.Text=L.T("撮影をキャンセルしました");
                RegisterKeys(false);
            }
        }
        void ShowPreview() {
            if(selectedCapture==null)return;
            if(preview==null||preview.IsDisposed) {
                preview=new PreviewForm();
                preview.HistorySelected+=SelectCapture;
                preview.ImageSaved+=delegate(CaptureEntry entry) {if(history.Items.Contains(entry)) {RefreshHistorySelector();UpdateRecentInfo();}};
                preview.ImageEdited+=delegate(CaptureEntry entry) {if(history.Items.Contains(entry)) {RefreshHistorySelector();UpdateRecentInfo();}};
                preview.EditorAvailable=delegate {return !busy&&!editingSettings;};
                preview.ModalDialogChanged+=delegate(bool open) {editingSettings=open;Enabled=!open;if(open)UnregisterKeys();else if(!exiting)RegisterKeys();};
            }
            preview.Display(selectedCapture.Image,selectedCapture.SavedPath,selectedCapture.IsSaved?L.T("保存済み"):L.T("撮影画像"),settings,selectedCapture.TakenAt,selectedCapture);
            preview.SetHistory(history.Items,selectedCapture);
        }
    }
}
