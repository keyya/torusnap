using System;
using System.IO;
using Microsoft.Win32;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class StartupManager {
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Entry="ToruSnap";
        const string LegacyEntry="Screenlet";
        internal static string BuildCommand(string executable) {
            if(String.IsNullOrWhiteSpace(executable)||executable.IndexOf('"')>=0)throw new ArgumentException(L.T("自動起動するアプリのパスが正しくありません。"));
            string command="\""+Path.GetFullPath(executable)+"\" --tray";
            if(command.Length>260)throw new ArgumentException(L.T("保存場所のパスが長すぎるため、自動起動に登録できません。"));
            return command;
        }
        internal static string Executable {
            get {string canonical=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ToruSnap.exe");return File.Exists(canonical)?canonical:Application.ExecutablePath;}
        }
        static string ReadCommand() {
            using(var key=Registry.CurrentUser.OpenSubKey(RunKey)) {
                if(key==null)return null;
                return key.GetValue(Entry,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string
                    ??key.GetValue(LegacyEntry,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
            }
        }
        static void WriteCommand(string command) {
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
                if(command==null)key.DeleteValue(Entry,false);
                else key.SetValue(Entry,command,RegistryValueKind.String);
                key.DeleteValue(LegacyEntry,false);
            }
        }
        internal static void MigrateRegistration() {
            using(var key=Registry.CurrentUser.OpenSubKey(RunKey)) {
                if(key==null||key.GetValue(LegacyEntry)==null)return;
            }
            WriteCommand(BuildCommand(Executable));
        }
        internal static void SaveSettings(Settings previous,Settings next,string path) {SaveSettings(previous,next,path,ReadCommand,WriteCommand,Executable);}
        internal static void SaveSettings(Settings previous,Settings next,string path,Func<string> read,Action<string> write,string executable) {
            string before=null;bool changed=false;
            if(previous.StartWithWindows||next.StartWithWindows) {
                before=read();string after=next.StartWithWindows?BuildCommand(executable):null;
                changed=before!=after;if(changed)write(after);
            }
            try {next.Save(path);}catch {if(changed)write(before);throw;}
        }
    }
}
