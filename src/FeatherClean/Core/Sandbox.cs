using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;

namespace FeatherClean.Core
{
    public sealed class SandboxSite
    {
        public string Group;
        public string Name;
        public string Url;
        public string Emoji;
    }

    public enum SandboxState { Ready, HomeEdition, FeatureOff, NotWindows }

    /// <summary>
    /// 은행·공공 사이트를 윈도 샌드박스(1회용 가상 PC) 안에서 엶 — 보안 프로그램은 샌드박스 안에만 깔리고 닫으면 사라짐.
    /// 식탁보와 같은 원리를 새로 구현 (코드는 쓰지 않음)
    /// </summary>
    public static class Sandbox
    {
        public static readonly List<SandboxSite> Sites = new List<SandboxSite>
        {
            new SandboxSite { Group = "공공", Name = "홈택스", Url = "https://www.hometax.go.kr", Emoji = "office" },
            new SandboxSite { Group = "공공", Name = "정부24", Url = "https://www.gov.kr", Emoji = "office" },
            new SandboxSite { Group = "공공", Name = "위택스", Url = "https://www.wetax.go.kr", Emoji = "office" },
            new SandboxSite { Group = "공공", Name = "인터넷등기소", Url = "https://www.iros.go.kr", Emoji = "office" },
            new SandboxSite { Group = "공공", Name = "4대사회보험", Url = "https://www.4insure.or.kr", Emoji = "office" },
            new SandboxSite { Group = "업무", Name = "나라장터", Url = "https://www.g2b.go.kr", Emoji = "card" },
            new SandboxSite { Group = "업무", Name = "e나라도움", Url = "https://www.gosims.go.kr", Emoji = "card" },
            new SandboxSite { Group = "업무", Name = "IRIS 범부처통합연구지원", Url = "https://www.iris.go.kr", Emoji = "card" },
            new SandboxSite { Group = "은행", Name = "KB국민은행", Url = "https://www.kbstar.com", Emoji = "bank" },
            new SandboxSite { Group = "은행", Name = "신한은행", Url = "https://www.shinhan.com", Emoji = "bank" },
            new SandboxSite { Group = "은행", Name = "우리은행", Url = "https://www.wooribank.com", Emoji = "bank" },
            new SandboxSite { Group = "은행", Name = "하나은행", Url = "https://www.kebhana.com", Emoji = "bank" },
            new SandboxSite { Group = "은행", Name = "NH농협은행", Url = "https://banking.nonghyup.com", Emoji = "bank" },
            new SandboxSite { Group = "은행", Name = "IBK기업은행", Url = "https://www.ibk.co.kr", Emoji = "bank" },
            new SandboxSite { Group = "은행", Name = "iM뱅크(대구은행)", Url = "https://www.imbank.co.kr", Emoji = "bank" },
            new SandboxSite { Group = "은행", Name = "우체국예금", Url = "https://www.epostbank.go.kr", Emoji = "bank" },
        };

        private static string ExePath { get { return Path.Combine(Environment.SystemDirectory, "WindowsSandbox.exe"); } }
        public static string CertFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow\NPKI"); } }
        public static bool HasCerts { get { return Directory.Exists(CertFolder); } }

        public static SandboxState Check(SysInfo info)
        {
            if (!Env.IsWindows) return SandboxState.NotWindows;
            if (File.Exists(ExePath)) return SandboxState.Ready;
            if (info != null && info.IsHome) return SandboxState.HomeEdition;
            return SandboxState.FeatureOff;
        }

        public static string StateText(SandboxState s)
        {
            switch (s)
            {
                case SandboxState.Ready: return "준비됨";
                case SandboxState.HomeEdition: return "Windows Home에는 Windows 샌드박스가 없어요. Pro·Enterprise·Education에서만 쓸 수 있어요.";
                case SandboxState.FeatureOff: return "Windows 샌드박스 기능이 꺼져 있어요. 'Windows 기능 켜기/끄기'에서 'Windows 샌드박스'를 체크하고 PC를 다시 시작해 주세요.";
                default: return "윈도우에서만 쓸 수 있어요.";
            }
        }

        /// <summary>윈도 기능 켜기/끄기 창 (사용자가 직접 체크 — 숨긴 명령 실행 안 함)</summary>
        public static void OpenFeatures() { Shell.Open("optionalfeatures.exe"); }

        /// <summary>샌드박스 설정 파일(.wsb)을 만들어 실행. 실패하면 이유</summary>
        public static string Launch(string url, bool withCerts)
        {
            if (string.IsNullOrWhiteSpace(url)) return "주소를 입력해 주세요.";
            url = url.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) return "주소 형식이 맞지 않아요.";
            // 따옴표 안이라 & 등은 그대로 두고, 배치 파일에서 특별한 % 만 두 번 씀 (AbsoluteUri는 따옴표를 %22로 바꿔 줌)
            url = u.AbsoluteUri.Replace("%", "%%");
            try
            {
                var dir = Path.Combine(AppPaths.DataDir, "sandbox");
                Directory.CreateDirectory(dir);
                var cmd = new StringBuilder();
                cmd.AppendLine("@echo off");
                cmd.AppendLine("if exist \"C:\\FeatherCerts\" xcopy \"C:\\FeatherCerts\" \"%USERPROFILE%\\AppData\\LocalLow\\NPKI\\\" /E /I /Y /Q >nul");
                cmd.AppendLine("start \"\" \"" + url + "\"");
                File.WriteAllText(Path.Combine(dir, "start.cmd"), cmd.ToString(), new UTF8Encoding(false));

                var wsb = new StringBuilder();
                wsb.AppendLine("<Configuration>");
                wsb.AppendLine("  <Networking>Enable</Networking>");
                wsb.AppendLine("  <ClipboardRedirection>Enable</ClipboardRedirection>");
                wsb.AppendLine("  <PrinterRedirection>Enable</PrinterRedirection>");
                wsb.AppendLine("  <MappedFolders>");
                wsb.AppendLine("    <MappedFolder><HostFolder>" + SecurityElement.Escape(dir) + "</HostFolder><SandboxFolder>C:\\FeatherSandbox</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>");
                if (withCerts && HasCerts)
                    wsb.AppendLine("    <MappedFolder><HostFolder>" + SecurityElement.Escape(CertFolder) + "</HostFolder><SandboxFolder>C:\\FeatherCerts</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>");
                wsb.AppendLine("  </MappedFolders>");
                wsb.AppendLine("  <LogonCommand><Command>C:\\FeatherSandbox\\start.cmd</Command></LogonCommand>");
                wsb.AppendLine("</Configuration>");
                var wsbPath = Path.Combine(dir, "깃털클리너 샌드박스.wsb");
                File.WriteAllText(wsbPath, wsb.ToString(), new UTF8Encoding(false));
                Process.Start(new ProcessStartInfo(ExePath, "\"" + wsbPath + "\"") { UseShellExecute = true });
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
