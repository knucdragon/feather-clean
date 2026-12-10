using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean
{
    /// <summary>화면 점검용 시험 자료 (실제 PC는 건드리지 않음)</summary>
    public static class DemoData
    {
        private const long MB = 1024L * 1024, GB = MB * 1024;

        public static AppState Make()
        {
            var s = new AppState { Demo = true };
            s.Info = new SysInfo
            {
                Os = "Windows 11 Pro", Edition = "Professional", OsVersion = "24H2 (26100.2605)", Build = 26100,
                Cpu = "13th Gen Intel Core i7-1360P", Cores = 16, RamTotal = 16 * GB, RamFree = 5 * GB + 300 * MB, RamLoad = 67,
                Gpu = "Intel Iris Xe Graphics", Uptime = TimeSpan.FromHours(151), PowerPlan = "균형 조정", Board = "LG Electronics 16Z90R",
            };
            s.Info.Drives.Add(new DriveStat { Letter = "C:", Label = "", Total = 476 * GB, Free = 41 * GB, Ssd = true, IsSystem = true });
            s.Info.Drives.Add(new DriveStat { Letter = "D:", Label = "자료", Total = 931 * GB, Free = 388 * GB, Ssd = false });

            s.Apps = Apps();
            s.Startups = Startups(s.Apps);
            s.Running = Running(s.Apps, s.Startups);
            s.Junk = Junk(s.Apps);
            s.Space = Space();
            s.Dups = Dups();
            s.Menus = Menus();
            Browsers(s);
            s.Updates = Updates(s.Apps);
            s.Traces = new List<SecurityTrace>
            {
                new SecurityTrace { Kind = TraceKind.Certificate, Title = "INTEREZEN CA", Owner = "IPinside", Thumbprint = "DEMO1", Machine = true, Detail = "모든 사용자 인증서 저장소 · 2021.06.09~2041.06.04" },
                new SecurityTrace { Kind = TraceKind.Certificate, Title = "LumenSoft CA", Owner = "KeySharp CertRelay", Thumbprint = "DEMO2", Machine = true, Detail = "모든 사용자 인증서 저장소 · 2012.08.08~2052.07.29" },
                new SecurityTrace { Kind = TraceKind.Folder, Title = "DreamSecurity", Owner = "MagicLine4NX", Path = @"C:\Program Files (x86)\DreamSecurity", Machine = true, Size = 23 * MB, Detail = @"C:\Program Files (x86)\DreamSecurity" },
            };
            return s;
        }

        private static List<MenuEntry> Menus()
        {
            Func<string, string, string, string, string, bool, MenuEntry> m = (name, pub, file, kind, where, on) =>
            {
                var e = new MenuEntry { Key = "demo|" + name, Name = name, Publisher = pub, File = file, Enabled = on };
                if (kind == "x") e.Clsid = "{00000000-0000-0000-0000-00000000000" + (name.Length % 10) + "}"; else e.VerbPaths.Add(@"*\shell\" + name);
                foreach (var w in where.Split(',')) e.Where.Add(w);
                return e;
            };
            var l = new List<MenuEntry>
            {
                m("Bandizip", "Bandisoft.com", @"C:\Program Files\Bandizip\bdzshl64.dll", "x", "파일,폴더", true),
                m("Code(으)로 열기", "Microsoft Corporation", @"C:\Users\me\AppData\Local\Programs\Microsoft VS Code\Code.exe", "v", "파일,폴더,폴더 빈 곳", true),
                m("Git Bash Here", "The Git Development Community", @"C:\Program Files\Git\git-bash.exe", "v", "폴더,폴더 빈 곳", true),
                m("알약으로 검사하기", "ESTsoft Corp.", @"C:\Program Files\ESTsoft\ALYac\AYShellExt.dll", "x", "파일,폴더", false),
                m("NVIDIA 제어판", "NVIDIA Corporation", @"C:\Windows\System32\nvcplui.exe", "v", "바탕 화면", true),
                m("Notepad++로 편집", "Notepad++", @"C:\Program Files\Notepad++\NppShell.dll", "x", "파일", true),
            };
            l[1].Publisher = "Microsoft Corporation"; l[1].IsWindows = false;
            l[4].IsWindows = false;
            var cp = new MenuEntry { Key = "demo|copilot", Clsid = "{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", Name = "Copilot에 물어보기", Publisher = "Microsoft", Packaged = true, IsWindows = true };
            cp.Where.Add("파일");
            l.Add(cp);
            return l;
        }

        private static void Browsers(AppState s)
        {
            var chrome = new BrowserProfile { Browser = "chrome", BrowserName = "크롬", Process = "chrome", Exe = "chrome.exe", Scheme = "chrome", DirName = "Default", Name = null, Dir = @"C:\demo\chrome" };
            var edge = new BrowserProfile { Browser = "edge", BrowserName = "엣지", Process = "msedge", Exe = "msedge.exe", Scheme = "edge", DirName = "Default", Name = null, Dir = @"C:\demo\edge" };
            var whale = new BrowserProfile { Browser = "whale", BrowserName = "웨일", Process = "whale", Exe = "whale.exe", Scheme = "whale", DirName = "Default", Name = null, Dir = @"C:\demo\whale" };
            s.Profiles = new List<BrowserProfile> { chrome, edge, whale };
            var now = DateTime.Now;
            s.Extensions = new List<BrowserExtension>
            {
                new BrowserExtension { Profile = chrome, Id = "a1", Name = "Easy Weather Tab", Description = "새 탭에서 날씨와 검색을 한 번에", Version = "3.2.1", FromStore = false, ChangesSearch = true, AllSites = true, Installed = now.AddDays(-40) },
                new BrowserExtension { Profile = chrome, Id = "a2", Name = "PDF Converter Online", Description = "PDF를 Word로 바꿔요", Version = "1.0.4", Enabled = false, Installed = now.AddDays(-400), LastActivity = now.AddDays(-380) },
                new BrowserExtension { Profile = chrome, Id = "a3", Name = "네이버 영어사전", Description = "단어를 두 번 눌러 뜻을 봐요", Version = "2.1.0", Installed = now.AddDays(-700), LastActivity = now.AddDays(-260), AllSites = true },
                new BrowserExtension { Profile = chrome, Id = "a4", Name = "Google 문서 오프라인", Description = "인터넷 없이 문서를 편집해요", Version = "1.92.1", ByDefault = true, Installed = now.AddDays(-900), LastActivity = now.AddDays(-2) },
                new BrowserExtension { Profile = chrome, Id = "a5", Name = "uBlock Origin", Description = "광고를 가려 줘요", Version = "1.61.0", AllSites = true, Installed = now.AddDays(-300), LastActivity = now.AddDays(-1) },
                new BrowserExtension { Profile = edge, Id = "b1", Name = "회사 SSO", Description = "회사 시스템에 한 번에 로그인", Version = "5.0", ByPolicy = true, FromStore = false, Installed = now.AddDays(-120) },
                new BrowserExtension { Profile = whale, Id = "c1", Name = "파파고 번역", Description = "웹 페이지를 번역해요", Version = "2.4.0", Installed = now.AddDays(-200), LastActivity = now.AddDays(-30) },
            };
            var r = new CookieReport();
            r.Sources.Add(new CookieSource { Profile = chrome, Count = 1284 });
            r.Sources.Add(new CookieSource { Profile = whale, Count = 312 });
            r.Sources.Add(new CookieSource { Profile = edge, Error = "엣지가 열려 있어서 읽지 못했어요" });
            Action<string, long, bool, string> site = (d, n, keep, b) => { var c = new CookieSite { Site = d, Count = n, Keep = keep }; foreach (var x in b.Split(',')) c.Browsers.Add(x); r.Sites.Add(c); };
            site("google.com", 214, true, "크롬,웨일");
            site("naver.com", 166, true, "크롬,웨일");
            site("youtube.com", 58, true, "크롬");
            site("kakao.com", 31, true, "크롬");
            site("doubleclick.net", 188, false, "크롬,웨일");
            site("coupang.com", 92, false, "크롬");
            site("criteo.com", 77, false, "크롬");
            site("tistory.com", 64, false, "크롬,웨일");
            site("adnxs.com", 61, false, "크롬");
            site("11st.co.kr", 40, false, "웨일");
            site("hometax.go.kr", 22, false, "크롬");
            s.Cookies = r;
        }

        private static UpdateReport Updates(List<InstalledApp> apps)
        {
            var r = new UpdateReport { Checked = DateTime.Now.AddMinutes(-3) };
            Action<string, string, string, string, string> u = (n, id, cur, av, src) => r.Items.Add(new AppUpdate { Name = n, Id = id, Current = cur, Available = av, Source = src, App = apps.FirstOrDefault(a => a.Name.StartsWith(n.Split(' ')[0])) });
            u("Google Chrome", "Google.Chrome", "131.0.6778.86", "131.0.6778.140", "winget");
            u("카카오톡", "Kakao.KakaoTalk", "4.2.1.4089", "4.2.3.4120", "winget");
            u("Notepad++", "Notepad++.Notepad++", "8.7.1", "8.7.4", "winget");
            u("7-Zip 24.08 (x64)", "7zip.7zip", "24.08", "24.09", "winget");
            u("Zoom Workplace", "Zoom.Zoom", "< 6.2.0", "6.3.0.52884", "winget");
            r.Items.Add(new AppUpdate { Name = "Microsoft Visual C++ 2015-2022 Redistributable (x64)", Id = "Microsoft.VCRedist.2015+…", Current = "14.38.33135.0", Available = "14.42.34433.0", Source = "winget", Truncated = true });
            return r;
        }

        private static InstalledApp A(List<InstalledApp> list, string name, string pub, double mb, string ver, int daysAgo, string loc = null)
        {
            var a = new InstalledApp
            {
                Id = "demo-" + list.Count, Name = name, Publisher = pub, Size = (long)(mb * MB), Version = ver,
                InstallDate = DateTime.Today.AddDays(-daysAgo), InstallLocation = loc ?? "", UninstallString = "uninstall.exe",
            };
            AppScanner.Classify(a);
            list.Add(a);
            return a;
        }

        private static List<InstalledApp> Apps()
        {
            var l = new List<InstalledApp>();
            A(l, "AhnLab Safe Transaction", "AhnLab, Inc.", 38, "1.4.2.19", 410, @"C:\Program Files\AhnLab\Safe Transaction");
            A(l, "TouchEn nxKey with E2E for 32bit", "RaonSecure Co., Ltd.", 12, "1.0.0.82", 380, @"C:\Program Files (x86)\RaonSecure\TouchEn nxKey");
            A(l, "IPinside LWS Agent", "Interezen Co., Ltd.", 9, "3.0.0.18", 380, @"C:\Program Files (x86)\IPinside_LWS");
            A(l, "Wizvera Veraport", "Wizvera", 6, "3.8.7.1", 520);
            A(l, "Delfino G3 (x64)", "Wizvera", 14, "3.6.9.3", 520);
            A(l, "MagicLine4NX", "DreamSecurity", 15, "1.0.9.1", 300);
            A(l, "AnySign4PC", "Hancom WITH", 21, "1.1.4.5", 260);
            A(l, "INISAFE CrossWeb EX V3", "INITECH", 19, "3.3.2.42", 190);
            A(l, "nProtect Online Security V1.0(PFS)", "INCA Internet Co., Ltd.", 44, "2024.11.4.1", 95);
            A(l, "한컴오피스 2022", "Hancom Inc.", 1840, "12.0.0.3650", 640, @"C:\Program Files (x86)\HNC\Office 2022");
            A(l, "카카오톡", "Kakao Corp.", 890, "25.9.1", 700, @"C:\Program Files (x86)\Kakao\KakaoTalk");
            A(l, "Microsoft Edge WebView2 Runtime", "Microsoft Corporation", 640, "131.0.2903.86", 30);
            A(l, "Microsoft Visual C++ 2015-2022 Redistributable (x64)", "Microsoft Corporation", 25, "14.40.33810.0", 200);
            A(l, "Python 3.12.4 (64-bit)", "Python Software Foundation", 110, "3.12.4150.0", 160);
            A(l, "Node.js", "Node.js Foundation", 95, "22.11.0", 60);
            A(l, "Git", "The Git Development Community", 330, "2.47.1", 60, @"C:\Program Files\Git");
            A(l, "Zoom Workplace", "Zoom Video Communications, Inc.", 320, "6.2.11", 220);
            A(l, "Steam", "Valve Corporation", 680, "2.10.91.91", 900, @"C:\Program Files (x86)\Steam");
            A(l, "Discord", "Discord Inc.", 410, "1.0.9173", 300);
            A(l, "곰플레이어", "GOM & Company", 110, "2.3.105", 1200);
            A(l, "Bandizip", "Bandisoft.com", 25, "7.36", 150);
            A(l, "Adobe Acrobat (64-bit)", "Adobe", 1210, "24.005.20320", 330);
            A(l, "Logi Options+", "Logitech", 640, "1.84.641", 90);
            A(l, "NAVER Whale", "NAVER Corp.", 390, "4.29.282.14", 45);
            A(l, "Google Chrome", "Google LLC", 610, "131.0.6778.140", 20, @"C:\Program Files\Google\Chrome\Application");
            A(l, "LM Studio", "LM Studio", 450, "0.3.5", 70);
            A(l, "알툴바", "ESTsoft Corp.", 18, "3.6.0", 1500);
            var orphan = A(l, "Pinokio", "", 0, "", 140);
            orphan.IsOrphan = true;
            AppScanner.Classify(orphan);
            var store = new InstalledApp { Id = "demo-store-1", Name = "Microsoft Clipchamp", Publisher = "Microsoft Corp.", IsStoreApp = true, PackageFamilyName = "Clipchamp.Clipchamp_yxz26nhyzhsrt", Size = 220 * MB, InstallDate = DateTime.Today.AddDays(-300) };
            AppScanner.Classify(store);
            l.Add(store);
            var sol = new InstalledApp { Id = "demo-store-2", Name = "Microsoft Solitaire Collection", Publisher = "Microsoft Studios", IsStoreApp = true, PackageFamilyName = "Microsoft.MicrosoftSolitaireCollection_8wekyb3d8bbwe", Size = 150 * MB, InstallDate = DateTime.Today.AddDays(-300) };
            AppScanner.Classify(sol);
            l.Add(sol);
            return l;
        }

        private static StartupItem St(List<StartupItem> l, IList<InstalledApp> apps, StartupKind k, string name, string pub, string exe, bool on, bool machine = false, bool missing = false, string trigger = "")
        {
            var it = new StartupItem
            {
                Kind = k, Name = name, ValueName = name, Publisher = pub, ExePath = exe, Command = "\"" + exe + "\"", Enabled = on, Machine = machine, Missing = missing, Trigger = trigger,
                Key = k + ":" + (machine ? "HKLM" : "HKCU") + ":" + name,
                Location = k == StartupKind.Run ? (machine ? "HKLM\\…\\Run" : "HKCU\\…\\Run") : k == StartupKind.Folder ? "시작 프로그램 폴더" : k == StartupKind.Task ? "작업 스케줄러" : k == StartupKind.Service ? "서비스" : "스토어 앱",
            };
            StartupScanner.Classify(it, apps);
            l.Add(it);
            return it;
        }

        private static List<StartupItem> Startups(IList<InstalledApp> apps)
        {
            var l = new List<StartupItem>();
            St(l, apps, StartupKind.Run, "SecurityHealth", "Microsoft Corporation", @"C:\Windows\System32\SecurityHealthSystray.exe", true, true);
            St(l, apps, StartupKind.Run, "OneDrive", "Microsoft Corporation", @"C:\Users\user\AppData\Local\Microsoft\OneDrive\OneDrive.exe", true);
            St(l, apps, StartupKind.Run, "KakaoTalk", "Kakao Corp.", @"C:\Program Files (x86)\Kakao\KakaoTalk\KakaoTalk.exe", true);
            St(l, apps, StartupKind.Run, "Steam", "Valve Corporation", @"C:\Program Files (x86)\Steam\steam.exe", true);
            St(l, apps, StartupKind.Run, "Discord", "Discord Inc.", @"C:\Users\user\AppData\Local\Discord\Update.exe", true);
            St(l, apps, StartupKind.Run, "Zoom", "Zoom Video Communications, Inc.", @"C:\Users\user\AppData\Roaming\Zoom\bin\Zoom.exe", true);
            St(l, apps, StartupKind.Run, "MicrosoftEdgeAutoLaunch_8F1C", "Microsoft Corporation", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", true);
            St(l, apps, StartupKind.Run, "IPinside LWS Agent", "Interezen Co., Ltd.", @"C:\Program Files (x86)\IPinside_LWS\I3GProc.exe", true, true);
            St(l, apps, StartupKind.Run, "TouchEn nxKey", "RaonSecure Co., Ltd.", @"C:\Program Files (x86)\RaonSecure\TouchEn nxKey\CKAgentNXE.exe", true, true);
            St(l, apps, StartupKind.Run, "Logi Options+", "Logitech", @"C:\Program Files\LogiOptionsPlus\logioptionsplus_agent.exe", true);
            St(l, apps, StartupKind.Run, "Spotify", "Spotify AB", @"C:\Users\user\AppData\Roaming\Spotify\Spotify.exe", false);
            St(l, apps, StartupKind.Folder, "Pinokio.lnk", "", @"C:\Users\user\AppData\Local\Programs\Pinokio\Pinokio.exe", true, false, true);
            St(l, apps, StartupKind.Run, "LMStudio", "", @"C:\Users\user\AppData\Local\LM-Studio\LM Studio.exe", true, false, true);
            St(l, apps, StartupKind.Task, "GoogleUpdaterTaskSystem", "Google LLC", @"C:\Program Files (x86)\Google\GoogleUpdater\updater.exe", true, true, false, "로그온할 때 · 매일");
            St(l, apps, StartupKind.Task, "Adobe Acrobat Update Task", "Adobe Inc.", @"C:\Program Files (x86)\Common Files\Adobe\ARM\1.0\AdobeARM.exe", true, true, false, "로그온할 때");
            var svc = St(l, apps, StartupKind.Service, "AhnLab Safe Transaction Application", "AhnLab, Inc.", @"C:\Program Files\AhnLab\Safe Transaction\ASDSvc.exe", true);
            svc.ValueName = "AhnLabSafeTransaction"; svc.ServiceStart = 2; svc.Running = true;
            var svc2 = St(l, apps, StartupKind.Service, "TouchEn nxKey Service", "RaonSecure Co., Ltd.", @"C:\Program Files (x86)\RaonSecure\TouchEn nxKey\CKAgentNXE.exe", true);
            svc2.ValueName = "TouchEnNxKeySvc"; svc2.ServiceStart = 2; svc2.Running = true;
            return l;
        }

        private static RunningGroup G(List<RunningGroup> l, string name, string pub, InstalledApp owner, params object[] procs)
        {
            var g = new RunningGroup { Name = name, Publisher = pub, Owner = owner };
            for (int i = 0; i + 3 < procs.Length + 1; i += 4)
            {
                var p = new RunningProc { Name = (string)procs[i], Path = (string)procs[i + 1], Memory = (long)((double)procs[i + 2] * MB), Cpu = (double)procs[i + 3], Pid = 1000 + l.Count * 10 + i };
                p.HasWindow = !(p.Name.EndsWith("Svc") || p.Name.StartsWith("CK") || p.Name.StartsWith("I3G") || p.Name == "steamwebhelper" || p.Name == "logioptionsplus_agent");
                g.Procs.Add(p);
            }
            l.Add(g);
            return g;
        }

        private static List<RunningGroup> Running(IList<InstalledApp> apps, IList<StartupItem> st)
        {
            Func<string, InstalledApp> app = n => apps.FirstOrDefault(a => a.Name.StartsWith(n));
            Func<string, StartupItem> start = n => st.FirstOrDefault(x => x.Name.StartsWith(n));
            var l = new List<RunningGroup>();
            G(l, "Google Chrome", "Google LLC", app("Google Chrome"),
                "chrome", @"C:\Program Files\Google\Chrome\Application\chrome.exe", 1450.0, 0.031,
                "chrome", @"C:\Program Files\Google\Chrome\Application\chrome.exe", 610.0, 0.012);
            var kakao = G(l, "카카오톡", "Kakao Corp.", app("카카오톡"), "KakaoTalk", @"C:\Program Files (x86)\Kakao\KakaoTalk\KakaoTalk.exe", 412.0, 0.004);
            kakao.AutoStarts.Add(start("KakaoTalk"));
            var steam = G(l, "Steam", "Valve Corporation", app("Steam"),
                "steam", @"C:\Program Files (x86)\Steam\steam.exe", 96.0, 0.002,
                "steamwebhelper", @"C:\Program Files (x86)\Steam\bin\cef\cef.win7x64\steamwebhelper.exe", 288.0, 0.006);
            steam.Procs[0].HasWindow = false;
            steam.AutoStarts.Add(start("Steam"));
            var asd = G(l, "AhnLab Safe Transaction", "AhnLab, Inc.", app("AhnLab Safe"), "ASDSvc", @"C:\Program Files\AhnLab\Safe Transaction\ASDSvc.exe", 84.0, 0.011);
            asd.Procs[0].Service = "AhnLabSafeTransaction";
            asd.AutoStarts.Add(start("AhnLab Safe"));
            var touch = G(l, "TouchEn nxKey", "RaonSecure Co., Ltd.", app("TouchEn"), "CKAgentNXE", @"C:\Program Files (x86)\RaonSecure\TouchEn nxKey\CKAgentNXE.exe", 14.0, 0.0);
            touch.AutoStarts.Add(start("TouchEn nxKey"));
            var ip = G(l, "IPinside LWS Agent", "Interezen Co., Ltd.", app("IPinside"), "I3GProc", @"C:\Program Files (x86)\IPinside_LWS\I3GProc.exe", 22.0, 0.001);
            ip.AutoStarts.Add(start("IPinside"));
            var disc = G(l, "Discord", "Discord Inc.", app("Discord"), "Discord", @"C:\Users\user\AppData\Local\Discord\app-1.0.9173\Discord.exe", 318.0, 0.008);
            disc.AutoStarts.Add(start("Discord"));
            var logi = G(l, "Logi Options+", "Logitech", app("Logi Options"), "logioptionsplus_agent", @"C:\Program Files\LogiOptionsPlus\logioptionsplus_agent.exe", 64.0, 0.001);
            logi.AutoStarts.Add(start("Logi Options"));
            G(l, "한컴오피스 한글", "Hancom Inc.", app("한컴오피스"), "Hwp", @"C:\Program Files (x86)\HNC\Office 2022\HOffice120\Bin\Hwp.exe", 236.0, 0.015);
            foreach (var g in l) { g.AutoStarts.RemoveAll(x => x == null); RunningScanner.Classify(g); }
            return l.OrderByDescending(g => g.Memory).ToList();
        }

        private static List<JunkItem> Junk(IList<InstalledApp> apps)
        {
            var list = JunkCatalog.Build(apps);
            var sizes = new Dictionary<string, double>
            {
                { "temp-user", 2310 }, { "temp-win", 640 }, { "recycle", 3420 }, { "wer-user", 186 }, { "thumb", 412 }, { "wu", 4870 }, { "do", 1230 },
                { "gpu", 845 }, { "discord", 512 }, { "kakao-temp", 1340 }, { "dev", 6120 }, { "drv-nv", 1980 }, { "upg", 0 }, { "dl-installers", 3150 },
            };
            int i = 0;
            foreach (var j in list)
            {
                double mb;
                if (!sizes.TryGetValue(j.Id, out mb)) mb = (i++ % 3 == 0) ? 0 : 120 + (j.Id.Length * 37 % 600);
                j.Size = (long)(mb * MB);
                j.Count = mb > 0 ? (int)(mb * 3) : 0;
                j.Checked = j.DefaultOn && j.Size > 0;
                if (j.Mode == JunkMode.OldInstallers)
                {
                    j.FileList = new List<JunkFile>
                    {
                        new JunkFile { Path = Path.Combine(AppPaths.Downloads, "KakaoTalk_Setup.exe"), Size = 98 * MB, Modified = DateTime.Today.AddDays(-210) },
                        new JunkFile { Path = Path.Combine(AppPaths.Downloads, "Hwp2022_Update.exe"), Size = 1410 * MB, Modified = DateTime.Today.AddDays(-140) },
                        new JunkFile { Path = Path.Combine(AppPaths.Downloads, "python-3.12.4-amd64.msi"), Size = 26 * MB, Modified = DateTime.Today.AddDays(-160) },
                        new JunkFile { Path = Path.Combine(AppPaths.Downloads, "ZoomInstallerFull.exe"), Size = 88 * MB, Modified = DateTime.Today.AddDays(-95) },
                    };
                    j.Size = j.FileList.Sum(f => f.Size);
                }
            }
            return list;
        }

        private static FolderNode N(FolderNode parent, string name, double gb, long files)
        {
            var n = new FolderNode { Name = name, Path = parent == null ? name : Path.Combine(parent.Path, name), Size = (long)(gb * GB), Files = files, Parent = parent };
            if (parent != null) parent.Children.Add(n);
            return n;
        }

        private static SpaceResult Space()
        {
            var root = N(null, @"C:\", 435, 1480000);
            var users = N(root, "Users", 214, 610000);
            var me = N(users, "user", 211, 600000);
            N(me, "AppData", 86, 410000);
            N(me, "Downloads", 48, 3200);
            N(me, "Documents", 31, 22000);
            N(me, "Videos", 26, 410);
            N(me, "Pictures", 12, 18000);
            N(me, "Desktop", 6.4, 900);
            N(me, ".lmstudio", 1.2, 40);
            N(users, "Public", 2.8, 300);
            N(root, "Windows", 38, 410000);
            N(root, "Program Files", 29, 160000);
            N(root, "Program Files (x86)", 17, 120000);
            N(root, "ProgramData", 9.4, 90000);
            N(root, "AMD", 1.1, 2100);
            root.OwnFiles = (long)(19.6 * GB);
            var r = new SpaceResult { Root = root, Files = root.Files, Took = TimeSpan.FromSeconds(38.2), Denied = 12 };
            Action<string, double, int> big = (p, gb, d) => r.Biggest.Add(new BigFile { Path = p, Size = (long)(gb * GB), Modified = DateTime.Today.AddDays(-d) });
            big(@"C:\hiberfil.sys", 6.3, 1);
            big(@"C:\pagefile.sys", 12.0, 0);
            big(Path.Combine(AppPaths.Videos, "2024 가족여행 원본.mp4"), 8.7, 410);
            big(Path.Combine(AppPaths.Downloads, "Win11_24H2_Korean_x64.iso"), 5.8, 300);
            big(Path.Combine(AppPaths.User, @".lmstudio\models\llama-3.1-8b-q4.gguf"), 4.9, 70);
            big(Path.Combine(AppPaths.Downloads, "Hwp2022_Update.exe"), 1.4, 140);
            big(Path.Combine(AppPaths.Documents, @"카카오톡 받은 파일\사업설명회 녹화.mp4"), 1.2, 60);
            big(Path.Combine(AppPaths.Local, @"Docker\wsl\disk\docker_data.vhdx"), 11.2, 200);
            r.Biggest = r.Biggest.OrderByDescending(b => b.Size).ToList();
            return r;
        }

        private static List<DupGroup> Dups()
        {
            var kakao = Path.Combine(AppPaths.Documents, "카카오톡 받은 파일");
            var l = new List<DupGroup>();
            Action<string, double, string[]> g = (kind, mb, paths) =>
            {
                var grp = new DupGroup { Size = (long)(mb * MB), Kind = kind };
                int i = 0;
                foreach (var p in paths) grp.Files.Add(new DupFile { Path = p, Size = grp.Size, Created = DateTime.Today.AddDays(-200 + 30 * i), Modified = DateTime.Today.AddDays(-200 + 30 * i++) });
                DupFinder.Advise(grp);
                l.Add(grp);
            };
            g("영상", 1240, new[] { Path.Combine(AppPaths.Videos, "사업설명회 녹화.mp4"), Path.Combine(kakao, "사업설명회 녹화.mp4") });
            g("문서", 18.4, new[] { Path.Combine(AppPaths.Documents, @"도약사업\2027 창업도약패키지 계획서.hwpx"), Path.Combine(AppPaths.Downloads, "2027 창업도약패키지 계획서 (1).hwpx"), Path.Combine(AppPaths.Desktop, "2027 창업도약패키지 계획서.hwpx") });
            g("사진", 6.2, new[] { Path.Combine(AppPaths.Pictures, @"2024\IMG_2041.jpg"), Path.Combine(kakao, "IMG_2041.jpg") });
            g("압축", 342, new[] { Path.Combine(AppPaths.Documents, "자료 백업.zip"), Path.Combine(AppPaths.Downloads, "자료 백업 - 복사본.zip") });
            g("설치 파일", 98, new[] { Path.Combine(AppPaths.Downloads, "KakaoTalk_Setup.exe"), Path.Combine(AppPaths.Downloads, "KakaoTalk_Setup (1).exe"), Path.Combine(AppPaths.Downloads, "KakaoTalk_Setup (2).exe") });
            return l;
        }

        /// <summary>기록 화면용 예시 (점검용 데이터 폴더에만 씀)</summary>
        public static void SeedHistory()
        {
            if (History.Items.Count > 0) return;
            var y = DateTime.Now.AddDays(-1);
            History.Add(new HistoryEntry { Time = y.AddHours(-2), Kind = "청소", Title = "임시 파일", Freed = 2310 * MB });
            History.Add(new HistoryEntry { Time = y.AddHours(-2), Kind = "청소", Title = "카카오톡 임시 파일", Freed = 1340 * MB });
            History.Add(new HistoryEntry { Time = y.AddHours(-1), Kind = "프로그램 삭제", Title = "알툴바", Detail = "ESTsoft Corp. · v3.6.0", Freed = 18 * MB });
            History.Add(new HistoryEntry { Time = y.AddHours(-1), Kind = "남은 폴더", Title = "ALToolbar", Detail = @"C:\Program Files (x86)\ESTsoft\ALToolbar", Freed = 6 * MB, ToRecycle = true });
            History.Add(new HistoryEntry { Time = DateTime.Now.AddMinutes(-40), Kind = "시작프로그램 끄기", Title = "Spotify", Detail = "시작프로그램", Undo = UndoKind.StartupOn, UndoData = "Run:HKCU:Spotify" });
            History.Add(new HistoryEntry { Time = DateTime.Now.AddMinutes(-38), Kind = "시작프로그램 끄기", Title = "Microsoft Edge 미리 실행", Detail = "시작프로그램", Undo = UndoKind.StartupOn, UndoData = "x", Undone = true });
            History.Add(new HistoryEntry { Time = DateTime.Now.AddMinutes(-12), Kind = "중복 파일", Title = "사본 4개", Freed = 1580 * MB, ToRecycle = true });
        }
    }
}
