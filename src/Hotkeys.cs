using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace ToruSnap {
    internal sealed class KeyChoice {
        internal readonly int Code;readonly string name;
        internal string Name {get {return L.T(name);}}
        internal KeyChoice(Keys code,string name) {Code=(int)code;this.name=name;}
        public override string ToString() {return Name;}
    }
    [DataContract] internal sealed class HotkeyBinding {
        [DataMember] public bool Enabled=true;
        [DataMember] public int Key;
        [DataMember] public int Modifiers=6;
        [OnDeserializing]void Defaults(StreamingContext context) {Enabled=true;Modifiers=6;}
        internal static readonly KeyChoice[] KeyChoices=BuildKeys();
        internal static HotkeyBinding Default(int kind) {return new HotkeyBinding {Key=(int)Keys.D1+kind,Modifiers=6,Enabled=kind!=3};}
        internal static string ActionName(int kind) {return kind==0?L.T("範囲を選択"):kind==1?L.T("全画面"):kind==2?L.T("ウィンドウ"):L.T("前回の範囲");}
        internal static bool AllowedKey(int key) {return Array.Exists(KeyChoices,delegate(KeyChoice choice) {return choice.Code==key;});}
        internal void Normalize(int kind) {if(!AllowedKey(Key))Key=Default(kind).Key;if((Modifiers&~15)!=0)Modifiers=6;}
        internal uint RegistrationModifiers {get {return (uint)Modifiers|0x4000;}}
        internal string DisplayName {
            get {
                var parts=new List<string>();if((Modifiers&2)!=0)parts.Add("Ctrl");if((Modifiers&1)!=0)parts.Add("Alt");if((Modifiers&4)!=0)parts.Add("Shift");if((Modifiers&8)!=0)parts.Add("Win");
                var choice=Array.Find(KeyChoices,delegate(KeyChoice item) {return item.Code==Key;});parts.Add(choice==null?L.T("未設定"):choice.Name);
                return String.Join("+",parts.ToArray());
            }
        }
        static KeyChoice[] BuildKeys() {
            var result=new List<KeyChoice>();
            for(int i=0;i<26;i++)result.Add(new KeyChoice((Keys)((int)Keys.A+i),((char)('A'+i)).ToString()));
            for(int i=0;i<10;i++)result.Add(new KeyChoice((Keys)((int)Keys.D0+i),i.ToString()));
            for(int i=0;i<24;i++)if(i!=11)result.Add(new KeyChoice((Keys)((int)Keys.F1+i),"F"+(i+1)));
            result.Add(new KeyChoice(Keys.PrintScreen,"PrintScreen"));result.Add(new KeyChoice(Keys.Pause,"Pause"));
            result.Add(new KeyChoice(Keys.Insert,"Insert"));result.Add(new KeyChoice(Keys.Delete,"Delete"));result.Add(new KeyChoice(Keys.Home,"Home"));result.Add(new KeyChoice(Keys.End,"End"));
            result.Add(new KeyChoice(Keys.PageUp,"PageUp"));result.Add(new KeyChoice(Keys.PageDown,"PageDown"));
            result.Add(new KeyChoice(Keys.Up,"↑"));result.Add(new KeyChoice(Keys.Down,"↓"));result.Add(new KeyChoice(Keys.Left,"←"));result.Add(new KeyChoice(Keys.Right,"→"));
            result.Add(new KeyChoice(Keys.Space,"Space"));result.Add(new KeyChoice(Keys.Tab,"Tab"));result.Add(new KeyChoice(Keys.Enter,"Enter"));result.Add(new KeyChoice(Keys.Escape,"Esc"));result.Add(new KeyChoice(Keys.Back,"Backspace"));
            result.Add(new KeyChoice(Keys.CapsLock,"CapsLock"));result.Add(new KeyChoice(Keys.NumLock,"NumLock"));result.Add(new KeyChoice(Keys.Scroll,"ScrollLock"));
            for(int i=0;i<10;i++)result.Add(new KeyChoice((Keys)((int)Keys.NumPad0+i),"テンキー "+i));
            result.Add(new KeyChoice(Keys.Add,"テンキー +"));result.Add(new KeyChoice(Keys.Subtract,"テンキー -"));result.Add(new KeyChoice(Keys.Multiply,"テンキー *"));result.Add(new KeyChoice(Keys.Divide,"テンキー /"));result.Add(new KeyChoice(Keys.Decimal,"テンキー ."));
            return result.ToArray();
        }
    }
    internal static class HotkeyRegistration {
        internal static string Validate(Settings settings) {
            if(!settings.Hotkeys)return null;
            var used=new Dictionary<string,int>();var bindings=settings.GetHotkeys();
            for(int i=0;i<bindings.Length;i++) {
                var binding=bindings[i];if(binding==null)return L.T("ショートカットを選択してください。");if(!binding.Enabled)continue;
                if(!HotkeyBinding.AllowedKey(binding.Key)||(binding.Modifiers&~15)!=0)return L.F("「{0}」のキーが正しくありません。",HotkeyBinding.ActionName(i));
                string signature=binding.Modifiers+":"+binding.Key;
                if(used.ContainsKey(signature))return L.F("「{0}」と「{1}」に同じキー（{2}）が設定されています。",HotkeyBinding.ActionName(used[signature]),HotkeyBinding.ActionName(i),binding.DisplayName);
                used.Add(signature,i);
            }
            return null;
        }
        internal static string Probe(IntPtr window,Settings settings) {
            string error=Validate(settings);if(error!=null||!settings.Hotkeys)return error;
            var registered=new List<int>();var bindings=settings.GetHotkeys();
            try {
                for(int i=0;i<bindings.Length;i++) {
                    var binding=bindings[i];if(!binding.Enabled)continue;
                    if(!Native.RegisterHotKey(window,4200+i,binding.RegistrationModifiers,(uint)binding.Key))return L.F("「{0}」の {1} は使用中、またはWindowsが予約しているため登録できません。別の組み合わせを選んでください。",HotkeyBinding.ActionName(i),binding.DisplayName);
                    registered.Add(4200+i);
                }
                return null;
            }finally {foreach(int id in registered)Native.UnregisterHotKey(window,id);}
        }
    }
    internal sealed class HotkeyEditor : UserControl {
        readonly CheckBox enabled,ctrl,alt,shift,win;
        readonly ComboBox key;
        readonly Label summary;
        bool globalEnabled=true;
        internal event EventHandler Changed;
        internal HotkeyEditor(int kind,HotkeyBinding binding) {
            Size=new System.Drawing.Size(480,126);BackColor=Theme.Surface;Tag=ThemeRole.Surface;
            enabled=new CheckBox {Text=HotkeyBinding.ActionName(kind),Location=new System.Drawing.Point(12,8),Size=new System.Drawing.Size(360,26),Font=new System.Drawing.Font("Yu Gothic UI",11,System.Drawing.FontStyle.Bold)};Controls.Add(enabled);
            Controls.Add(Theme.Label(L.T("キー"),12,43,42,30,10,Theme.Muted));
            key=new ThemedComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Location=new System.Drawing.Point(60,44),Size=new System.Drawing.Size(150,28),AccessibleName=L.F("{0}のキー",HotkeyBinding.ActionName(kind))};key.Items.AddRange(HotkeyBinding.KeyChoices);Controls.Add(key);
            summary=Theme.Label("",224,42,244,32,9,Theme.Ink);summary.AutoEllipsis=true;Controls.Add(summary);
            ctrl=Modifier("Ctrl",12);shift=Modifier("Shift",112);alt=Modifier("Alt",212);win=Modifier("Win",312);
            SetBinding(binding);
            enabled.CheckedChanged+=OnChanged;key.SelectedIndexChanged+=OnChanged;
            ctrl.CheckedChanged+=OnChanged;shift.CheckedChanged+=OnChanged;alt.CheckedChanged+=OnChanged;win.CheckedChanged+=OnChanged;
        }
        CheckBox Modifier(string name,int x) {var box=new CheckBox {Text=name,Location=new System.Drawing.Point(x,85),Size=new System.Drawing.Size(92,28)};Controls.Add(box);return box;}
        internal HotkeyBinding Value {get {return new HotkeyBinding {Enabled=enabled.Checked,Key=key.SelectedItem==null?0:((KeyChoice)key.SelectedItem).Code,Modifiers=(ctrl.Checked?2:0)|(shift.Checked?4:0)|(alt.Checked?1:0)|(win.Checked?8:0)};}}
        internal void SetBinding(HotkeyBinding binding) {
            enabled.Checked=binding.Enabled;key.SelectedIndex=Array.FindIndex(HotkeyBinding.KeyChoices,delegate(KeyChoice choice) {return choice.Code==binding.Key;});
            ctrl.Checked=(binding.Modifiers&2)!=0;shift.Checked=(binding.Modifiers&4)!=0;alt.Checked=(binding.Modifiers&1)!=0;win.Checked=(binding.Modifiers&8)!=0;UpdateState();
        }
        internal void SetGlobalEnabled(bool value) {globalEnabled=value;UpdateState();}
        void UpdateState() {enabled.Enabled=globalEnabled;key.Enabled=ctrl.Enabled=shift.Enabled=alt.Enabled=win.Enabled=globalEnabled&&enabled.Checked;summary.Text=enabled.Checked?Value.DisplayName:L.T("ショートカットなし");}
        void OnChanged(object sender,EventArgs args) {UpdateState();if(Changed!=null)Changed(this,EventArgs.Empty);}
    }
}
