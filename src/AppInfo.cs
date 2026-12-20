using System;
using System.Reflection;

namespace ToruSnap {
    internal static class AppInfo {
        internal const string RepositoryUrl="https://github.com/keyya/torusnap";
        internal static readonly string Version=ReadVersion();
        static string ReadVersion() {
            var assembly=typeof(AppInfo).Assembly;
            var info=(AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(assembly,typeof(AssemblyInformationalVersionAttribute));
            return info!=null&&!String.IsNullOrEmpty(info.InformationalVersion)?info.InformationalVersion:assembly.GetName().Version.ToString(3);
        }
        internal static string WindowTitle(string caption) {return caption+" v"+Version;}
    }
}
