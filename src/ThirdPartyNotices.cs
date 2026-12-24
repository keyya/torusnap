using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace ToruSnap {
    internal static class ThirdPartyNotices {
        internal const string FileName="THIRD-PARTY-NOTICES.txt";
        internal static Stream Open() {
            var stream=typeof(ThirdPartyNotices).Assembly.GetManifestResourceStream("ToruSnap.ThirdPartyNotices");
            if(stream==null)throw new InvalidOperationException(L.T("第三者ライセンスを読み込めませんでした。"));
            return stream;
        }

        // The original updater replaces only the executable. Refresh only unmodified
        // notices from known releases, leaving custom documents and links alone.
        internal static void RefreshLegacyCopy(string directory) {
            string file=Path.Combine(directory,FileName);
            string temporary=null;
            try {
                if(!File.Exists(file)||(File.GetAttributes(file)&(FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0)return;
                string digest;
                using(var sha=SHA256.Create())using(var input=File.OpenRead(file)) {
                    if(input.Length>1024*1024)return;
                    digest=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
                }
                if(digest!="D8BD3E104E456BE4E8F8F734E4625C9EB38BC2A3D8B5A76E92963F1FADC1F7A6" &&
                   digest!="F6F26C379545719825E5CC524411264436C22DBFF5140B5555618EF5E9E1F569")return;
                using(var input=Open()) {
                    temporary=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                    using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
                }
                File.Replace(temporary,file,null);
                temporary=null;
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            finally {
                if(temporary!=null)try {File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            }
        }
    }

    internal sealed class LicenseTextForm : ThemedForm {
        internal LicenseTextForm(bool thirdParty) {
            Text=L.T(thirdParty?"第三者ライセンス":"利用条件");ClientSize=new Size(750,520);MinimumSize=new Size(420,300);
            Font=new Font("Yu Gothic UI",10);StartPosition=FormStartPosition.CenterParent;
            ShowInTaskbar=false;MinimizeBox=false;
            var content=new TextBox {
                Name=thirdParty?"ThirdPartyText":"TermsText",AccessibleName=Text,Multiline=true,ReadOnly=true,
                Font=thirdParty?new Font("Consolas",10):Font,ScrollBars=ScrollBars.Vertical,WordWrap=true,
                Location=new Point(14,14),Size=new Size(722,448),
                Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right
            };
            // The updater delivers only the EXE. Keep both documents available offline.
            using(var reader=new StreamReader(thirdParty?ThirdPartyNotices.Open():typeof(LicenseTextForm).Assembly.GetManifestResourceStream("ToruSnap.Terms"),Encoding.UTF8))
                content.Text=reader.ReadToEnd().Replace("\r\n","\n").Replace("\n",Environment.NewLine);
            Controls.Add(content);
            var close=Theme.Button("閉じる",620,474,116,32);
            close.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;close.DialogResult=DialogResult.OK;
            Controls.Add(close);CancelButton=close;
            Shown+=delegate {content.Select(0,0);content.ScrollToCaret();};
        }
    }
}
