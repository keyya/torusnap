using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed class CaptureButton : Button {
        readonly string title, subtitle; string shortcut; readonly int kind;
        internal CaptureButton(string name, string description, string key, int type) { title=name; subtitle=description; shortcut=key; kind=type; Text=name; AccessibleName=name; SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor=Cursors.Hand; }
        internal void SetShortcut(string value) {shortcut=value;Text=L.T(title);AccessibleName=Text;AccessibleDescription=L.T(subtitle)+" / "+value;Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
            bool hover=ClientRectangle.Contains(PointToClient(Cursor.Position));
            g.Clear(kind == 0 ? Theme.Primary : hover ? Theme.Hover : Theme.Surface);
            Color ink = kind==0 ? Color.White : Theme.Ink;
            using(var pen=new Pen(kind==0 ? Color.White : Theme.Accent,2)) {
                var r=new Rectangle(19,20,29,23);
                if(kind==0) { pen.DashStyle=DashStyle.Dash; g.DrawRectangle(pen,r); }
                else { g.DrawRectangle(pen,r); if(kind==1) {g.DrawLine(pen,29,44,39,44);g.DrawLine(pen,34,44,34,49);} else g.DrawLine(pen,19,27,48,27); }
            }
            using(var font=new Font("Yu Gothic UI",13,FontStyle.Bold)) TextRenderer.DrawText(g,L.T(title),font,new Point(17,60),ink);
            using(var font=new Font("Yu Gothic UI",9)) {
                TextRenderer.DrawText(g,L.T(subtitle),font,new Point(17,92),kind==0 ? Color.FromArgb(200,239,230) : Theme.Muted);
                TextRenderer.DrawText(g,shortcut,font,new Rectangle(17,121,Width-34,24),ink,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            }
            if(Focused) using(var pen=new Pen(kind==0?Color.White:Theme.Accent)) {pen.DashStyle=DashStyle.Dot;g.DrawRectangle(pen,4,4,Width-9,Height-9);}
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
    }
    internal sealed class SettingsForm : ThemedForm {
        readonly Settings settings;
        TextBox folder, prefix; ComboBox format, filenameStyle; CheckBox save, copy, showPreview, includeCursor, tray, hotkeys, filenameDate;
        Label filenameExample;
        TrackBar quality;
        Label qualityValue,qualityHint;
        readonly DateTime exampleTime=DateTime.Now;
        readonly Func<Settings,string> checkShortcuts;
        readonly HotkeyEditor[] shortcutEditors=new HotkeyEditor[4];
        TabControl tabs;
        TabPage shortcutTab;
        Label shortcutHint;
        RadioButton lightMode,darkMode;
        CheckBox startup;
        ComboBox language;
        NumericUpDown historyLimit;
        readonly bool originalDark;
        readonly ToolTip cursorTip=new ToolTip();
        bool themeCommitted;
        internal SettingsForm(Settings value,Func<Settings,string> check=null) {
            checkShortcuts=check;
            originalDark=Theme.Dark;Theme.SetDark(value.DarkMode);
            settings=value; Text=AppInfo.WindowTitle(L.T("ToruSnap の設定")); ClientSize=new Size(540,720); Font=new Font("Yu Gothic UI",10); BackColor=Theme.Paper; FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false; MinimizeBox=false; StartPosition=FormStartPosition.CenterParent;
            Controls.Add(Theme.Label(L.T("保存と操作"),24,16,450,32,17,Theme.Ink));
            Controls.Add(Theme.Label(L.T("保存先フォルダー"),24,63,400,24,10,Theme.Muted));
            folder=new TextBox {Text=value.Folder,Location=new Point(24,94),Size=new Size(400,28)}; Controls.Add(folder);
            var browse=Theme.Button(L.T("参照…"),433,92,82,30); browse.Click+=delegate { using(var d=new FolderBrowserDialog { SelectedPath=folder.Text, Description=L.T("スクリーンショットの保存先") }) if(d.ShowDialog(this)==DialogResult.OK) folder.Text=d.SelectedPath; }; Controls.Add(browse);
            Controls.Add(Theme.Label(L.T("画像形式"),24,140,90,28,10,Theme.Muted));
            format=new ThemedComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(125,140),Size=new Size(150,28)};format.Items.AddRange(new object[]{"PNG","JPEG","WebP"});format.SelectedItem=value.Format;Controls.Add(format);
            Controls.Add(Theme.Label(L.T("画像品質"),24,177,100,30,10,Theme.Muted));
            quality=new TrackBar {Minimum=1,Maximum=100,Value=Math.Max(1,Math.Min(100,value.ImageQuality)),TickStyle=TickStyle.None,AutoSize=false,Location=new Point(121,177),Size=new Size(325,30),SmallChange=1,LargeChange=10,AccessibleName=L.T("保存する画像の品質（1から100）")};Controls.Add(quality);
            qualityValue=Theme.Label("",451,177,65,30,10,Theme.Ink);qualityValue.TextAlign=ContentAlignment.MiddleRight;Controls.Add(qualityValue);
            qualityHint=Theme.Label("",125,210,390,24,9,Theme.Muted);Controls.Add(qualityHint);
            Controls.Add(Theme.Label(L.T("保存ファイル名"),24,251,450,30,12,Theme.Ink));
            Controls.Add(Theme.Label(L.T("プレフィックス"),24,293,100,28,10,Theme.Muted));
            prefix=new TextBox {Text=value.FilenamePrefix,Location=new Point(125,293),Size=new Size(390,28),MaxLength=80,AccessibleName=L.T("ファイル名のプレフィックス")};Controls.Add(prefix);
            filenameDate=new CheckBox {Text=L.T("日時を付ける"),Checked=value.FilenameDate||value.FilenameTime,Location=new Point(125,333),Size=new Size(390,28)};Controls.Add(filenameDate);
            Controls.Add(Theme.Label(L.T("日時の書式"),24,373,100,28,10,Theme.Muted));
            filenameStyle=new ThemedComboBox {DropDownStyle=ComboBoxStyle.DropDown,Location=new Point(125,373),Size=new Size(390,28),MaxLength=100,AccessibleName=L.T("日時の書式（自由入力）")};
            filenameStyle.Items.AddRange(new object[]{"yyyyMMdd_HHmmss","yyyy-MM-dd_HH-mm-ss","yyyy-MM-dd_HH-mm-ss-fff","yyyy年MM月dd日_HH時mm分ss秒","yyyyMMdd","HHmmss"});filenameStyle.Text=String.IsNullOrEmpty(value.GetTimestampFormat())?"yyyyMMdd_HHmmss":value.GetTimestampFormat();Controls.Add(filenameStyle);
            Controls.Add(Theme.Label(L.T("yyyy=年 / MM=月 / dd=日 / HH=時 / mm=分 / ss=秒"),125,403,390,24,9,Theme.Muted));
            Controls.Add(Theme.Label(L.T("保存名の見本"),24,447,100,28,10,Theme.Muted));
            filenameExample=Theme.Label("",125,443,390,40,9,Theme.Ink);filenameExample.Tag=ThemeRole.Example;filenameExample.Padding=new Padding(8,0,8,0);filenameExample.AutoEllipsis=true;Controls.Add(filenameExample);
            Controls.Add(Theme.Label(L.T("同名の場合は _1、_2…を付けて保存します。"),125,486,390,24,9,Theme.Muted));
            save=Check(L.T("ファイルに自動保存する"),value.AutoSave,512); copy=Check(L.T("クリップボードにコピーする"),value.Copy,544); tray=Check(L.T("閉じるボタンでタスクトレイに格納する"),value.Tray,587); hotkeys=Check(L.T("撮影ショートカットを使う"),value.Hotkeys,620);
            showPreview=Check(L.T("撮影後にプレビューを表示する"),value.ShowPreview,576);
            includeCursor=Check(L.T("マウスカーソルを画像に含める"),value.IncludeCursor,608);
            includeCursor.AccessibleDescription=L.T("選択画面を開く直前のカーソルを含めます。");cursorTip.SetToolTip(includeCursor,includeCursor.AccessibleDescription);
            var ok=Theme.Button(L.T("保存する"),389,673,126,34);Theme.PrimaryButton(ok);ok.Click+=Save;Controls.Add(ok);AcceptButton=ok;
            var cancel=Theme.Button(L.T("キャンセル"),251,673,126,34);cancel.DialogResult=DialogResult.Cancel;Controls.Add(cancel);CancelButton=cancel;
            prefix.TextChanged+=delegate {UpdateFilenameExample();};filenameDate.CheckedChanged+=delegate {UpdateFilenameExample();};filenameStyle.TextChanged+=delegate {UpdateFilenameExample();};format.SelectedIndexChanged+=delegate {UpdateFilenameExample();UpdateQuality();};quality.ValueChanged+=delegate {UpdateQuality();};UpdateFilenameExample();UpdateQuality();
            BuildTabs(ok,cancel);
            FormClosed+=delegate {if(!themeCommitted)Theme.SetDark(originalDark);};
            RefreshTheme();
            L.ApplyTree(this);
        }
        protected override void RefreshTheme() {base.RefreshTheme();if(filenameExample!=null&&filenameStyle!=null)UpdateFilenameExample();if(qualityHint!=null)UpdateQuality();if(shortcutHint!=null)UpdateShortcutState();}
        protected override void RefreshLanguage() {base.RefreshLanguage();Text=AppInfo.WindowTitle(L.T("ToruSnap の設定"));if(includeCursor!=null)cursorTip.SetToolTip(includeCursor,L.T("選択画面を開く直前のカーソルを含めます。"));}
        protected override void Dispose(bool disposing) {if(disposing)cursorTip.Dispose();base.Dispose(disposing);}
        void BuildTabs(Button ok,Button cancel) {
            var existing=new List<Control>();foreach(Control control in Controls)existing.Add(control);
            tabs=new ThemedTabControl {Dock=DockStyle.Fill};
            var general=new TabPage(L.T("保存・画像")) {BackColor=Theme.Paper,AutoScroll=true};
            shortcutTab=new TabPage(L.T("ショートカット")) {BackColor=Theme.Paper,AutoScroll=true};tabs.TabPages.Add(general);tabs.TabPages.Add(shortcutTab);
            foreach(Control control in existing)if(control!=ok&&control!=cancel&&control!=hotkeys)general.Controls.Add(control);
            var footer=new Panel {Dock=DockStyle.Bottom,Height=52,BackColor=Theme.Paper};
            ok.Location=new Point(389,9);cancel.Location=new Point(251,9);footer.Controls.Add(ok);footer.Controls.Add(cancel);
            Controls.Add(footer);Controls.Add(tabs);tabs.BringToFront();
            shortcutTab.Controls.Add(Theme.Label(L.T("撮影ショートカット"),24,16,460,32,17,Theme.Ink));
            hotkeys.Location=new Point(24,60);shortcutTab.Controls.Add(hotkeys);
            shortcutTab.Controls.Add(Theme.Label(L.T("修飾キーは複数選択できます（例：Ctrl＋Alt＋Shift）。"),24,94,480,28,9,Theme.Muted));
            var bindings=settings.GetHotkeys();
            for(int i=0;i<shortcutEditors.Length;i++) {
                shortcutEditors[i]=new HotkeyEditor(i,bindings[i]) {Location=new Point(24,128+i*132)};
                shortcutEditors[i].Changed+=delegate {UpdateShortcutState();};shortcutTab.Controls.Add(shortcutEditors[i]);
            }
            shortcutHint=Theme.Label("",24,662,480,60,9,Theme.Muted);shortcutTab.Controls.Add(shortcutHint);
            var defaults=Theme.Button(L.T("初期設定に戻す"),24,732,165,34);defaults.Click+=delegate {for(int i=0;i<shortcutEditors.Length;i++)shortcutEditors[i].SetBinding(HotkeyBinding.Default(i));hotkeys.Checked=true;UpdateShortcutState();};shortcutTab.Controls.Add(defaults);
            hotkeys.CheckedChanged+=delegate {UpdateShortcutState();};UpdateShortcutState();
            var appearance=new TabPage(L.T("表示・起動")) {BackColor=Theme.Paper,AutoScroll=true};tabs.TabPages.Add(appearance);
            appearance.Controls.Add(Theme.Label(L.T("表示と起動"),24,16,460,32,17,Theme.Ink));
            appearance.Controls.Add(Theme.Label("表示言語",24,65,130,28,12,Theme.Ink));
            language=new ThemedComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(180,65),Size=new Size(300,28),AccessibleName=L.T("表示言語")};
            language.Items.AddRange(new object[]{"日本語","English"});language.SelectedIndex=settings.Language=="en"?1:0;appearance.Controls.Add(language);
            appearance.Controls.Add(Theme.Label("言語の変更は「保存する」で反映されます。",24,102,480,28,9,Theme.Muted));
            appearance.Controls.Add(Theme.Label(L.T("表示モード"),24,144,460,28,12,Theme.Ink));
            lightMode=new RadioButton {Text=L.T("ライトモード"),Checked=!settings.DarkMode,Location=new Point(24,181),Size=new Size(205,36)};
            darkMode=new RadioButton {Text=L.T("ダークモード"),Checked=settings.DarkMode,Location=new Point(255,181),Size=new Size(225,36)};appearance.Controls.Add(lightMode);appearance.Controls.Add(darkMode);
            var sample=new Panel {Location=new Point(24,239),Size=new Size(480,95),Tag=ThemeRole.Surface};appearance.Controls.Add(sample);
            sample.Controls.Add(Theme.Label("ToruSnap",16,10,440,32,15,Theme.Ink));sample.Controls.Add(Theme.Label(L.T("メイン・設定・プレビューに反映されます。"),16,48,440,28,10,Theme.Muted));
            startup=new CheckBox {Text=L.T("Windows起動時にタスクトレイへ常駐する"),Checked=settings.StartWithWindows,Location=new Point(24,365),Size=new Size(480,32)};appearance.Controls.Add(startup);
            appearance.Controls.Add(Theme.Label(L.T("次回のサインイン時に、メイン画面を表示せず起動します。\nオフにして保存すると、自動起動の登録を解除します。"),24,402,480,60,9,Theme.Muted));
            tray.Location=new Point(24,483);tray.Size=new Size(480,32);appearance.Controls.Add(tray);
            appearance.Controls.Add(Theme.Label(L.T("アプリの終了は、タスクトレイの右クリックから行えます。"),24,523,480,28,9,Theme.Muted));
            darkMode.CheckedChanged+=delegate {Theme.SetDark(darkMode.Checked);};
            var historyTab=new TabPage(L.T("履歴")) {BackColor=Theme.Paper,AutoScroll=true};tabs.TabPages.Add(historyTab);
            historyTab.Controls.Add(Theme.Label("撮影履歴",24,16,460,32,17,Theme.Ink));
            historyTab.Controls.Add(Theme.Label("撮影画像を一時的に保持します。初期値は10枚です。",24,66,480,42,9,Theme.Muted));
            historyTab.Controls.Add(Theme.Label("保持枚数",24,123,150,28,12,Theme.Ink));
            historyLimit=new NumericUpDown {Minimum=CaptureHistory.MinimumLimit,Maximum=CaptureHistory.MaximumLimit,Value=Math.Max(CaptureHistory.MinimumLimit,Math.Min(CaptureHistory.MaximumLimit,settings.HistoryLimit)),Location=new Point(180,123),Size=new Size(100,28),AccessibleName=L.T("保持枚数")};historyTab.Controls.Add(historyLimit);
            historyTab.Controls.Add(Theme.Label("枚",292,123,150,28,10,Theme.Ink));
            historyTab.Controls.Add(Theme.Label("上限を超えると古い画像から履歴から外れます。\n保持枚数を減らした場合も同様です。\n履歴はアプリ終了時に消えます。保存済みファイルは残ります。",24,178,480,90,9,Theme.Muted));
            historyTab.Controls.Add(Theme.Label("画像が大きいほどメモリ使用量が増えます。",24,290,480,28,9,Theme.Muted));
        }
        void CopyShortcutSettings(Settings value) {value.Hotkeys=hotkeys.Checked;value.RegionHotkey=shortcutEditors[0].Value;value.FullscreenHotkey=shortcutEditors[1].Value;value.WindowHotkey=shortcutEditors[2].Value;value.RepeatRegionHotkey=shortcutEditors[3].Value;}
        void UpdateShortcutState() {
            foreach(var editor in shortcutEditors)if(editor!=null)editor.SetGlobalEnabled(hotkeys.Checked);
            if(shortcutHint==null)return;
            var value=new Settings();CopyShortcutSettings(value);string error=HotkeyRegistration.Validate(value);
            shortcutHint.ForeColor=error==null?Theme.Muted:Theme.Error;
            shortcutHint.Text=error??(hotkeys.Checked?L.T("修飾キーなしの設定も可能です。\n他アプリやWindowsが使用しているキーは、保存時に確認します。"):L.T("撮影ショートカットは無効です。撮影ボタンは引き続き使えます。"));
        }
        void UpdateQuality() {
            quality.Enabled=(string)format.SelectedItem!="PNG";
            qualityValue.Text=quality.Enabled?quality.Value+"/100":"—";
            qualityHint.Text=!quality.Enabled?L.T("PNGは可逆圧縮のため、画像品質の調整はありません。"):(string)format.SelectedItem=="WebP"?(quality.Value==100?L.T("100：可逆圧縮（画質の劣化なし）"):L.T("低画質・軽量 ← → 高画質　／　100で可逆圧縮")):L.T("低画質・軽量 ← → 高画質（数値が高いほど画質を優先）");
        }
        Settings FilenameSettings() {return new Settings {FilenamePrefix=prefix.Text.Trim().TrimEnd('.'),FilenameDate=filenameDate.Checked,FilenameTime=filenameDate.Checked,FilenameDateTimeFormat=filenameStyle.Text.Trim(),Format=(string)format.SelectedItem};}
        void UpdateFilenameExample() {
            filenameStyle.Enabled=filenameDate.Checked;
            string error=ToruSnap.Capture.PrefixError(prefix.Text);
            if(error==null&&filenameDate.Checked)error=ToruSnap.Capture.TimestampFormatError(filenameStyle.Text.Trim());
            filenameExample.ForeColor=error==null?Theme.Ink:Theme.Error;
            filenameExample.Text=error??ToruSnap.Capture.FileName(FilenameSettings(),exampleTime);
        }
        CheckBox Check(string text,bool value,int y) { var c=new CheckBox {Text=text,Checked=value,Location=new Point(24,y),Size=new Size(455,28)};Controls.Add(c);return c; }
        void Save(object sender,EventArgs args) {
            try {
                if(String.IsNullOrWhiteSpace(folder.Text) || !System.IO.Path.IsPathRooted(folder.Text)) throw new Exception(L.T("保存先は絶対パスで指定してください。"));
                string full=System.IO.Path.GetFullPath(folder.Text);
                if(save.Checked) System.IO.Directory.CreateDirectory(full);
                string error=ToruSnap.Capture.PrefixError(prefix.Text);if(error!=null)throw new Exception(error);
                if(filenameDate.Checked) {error=ToruSnap.Capture.TimestampFormatError(filenameStyle.Text.Trim());if(error!=null)throw new Exception(error);}
                var next=FilenameSettings();next.Folder=full;next.AutoSave=save.Checked;next.Copy=copy.Checked;next.Tray=tray.Checked;next.Hotkeys=hotkeys.Checked;next.Delay=settings.Delay;next.ImageQuality=quality.Value;
                next.ShowPreview=showPreview.Checked;
                next.IncludeCursor=includeCursor.Checked;
                next.HistoryLimit=(int)historyLimit.Value;
                next.Language=language.SelectedIndex==1?"en":"ja";
                next.DarkMode=darkMode.Checked;next.StartWithWindows=startup.Checked;
                CopyShortcutSettings(next);
                next.LastRegion=settings.LastRegion;
                error=HotkeyRegistration.Validate(next);if(error==null&&checkShortcuts!=null)error=checkShortcuts(next);
                if(error!=null) {tabs.SelectedTab=shortcutTab;shortcutHint.ForeColor=Theme.Error;shortcutHint.Text=error;MessageBox.Show(this,error,L.T("ショートカットを確認してください"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
                StartupManager.SaveSettings(settings,next,Settings.FilePath);
                settings.Folder=next.Folder;settings.Format=next.Format;settings.AutoSave=next.AutoSave;settings.Copy=next.Copy;settings.Tray=next.Tray;settings.Hotkeys=next.Hotkeys;
                settings.ShowPreview=next.ShowPreview;
                settings.IncludeCursor=next.IncludeCursor;
                settings.HistoryLimit=next.HistoryLimit;
                settings.FilenamePrefix=next.FilenamePrefix;settings.FilenameDate=next.FilenameDate;settings.FilenameTime=next.FilenameTime;settings.FilenameStyle=next.FilenameStyle;
                settings.FilenameDateTimeFormat=next.FilenameDateTimeFormat;
                settings.ImageQuality=next.ImageQuality;
                settings.RegionHotkey=next.RegionHotkey;settings.FullscreenHotkey=next.FullscreenHotkey;settings.WindowHotkey=next.WindowHotkey;settings.RepeatRegionHotkey=next.RepeatRegionHotkey;
                settings.DarkMode=next.DarkMode;settings.StartWithWindows=next.StartWithWindows;themeCommitted=true;
                settings.Language=next.Language;L.SetLanguage(settings.Language);
                DialogResult=DialogResult.OK;Close();
            } catch(Exception ex) {MessageBox.Show(this,L.T("設定を保存できませんでした。\n")+ex.Message,"ToruSnap",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
}
