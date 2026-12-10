using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FeatherClean.Core;
using FeatherClean.Pages;
using FeatherClean.Ui;

namespace FeatherClean
{
    public static class Program
    {
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);

        [STAThread]
        public static int Main(string[] args)
        {
            string page = null;
            foreach (var a in args) if (a.StartsWith("/page=", StringComparison.OrdinalIgnoreCase)) page = a.Substring(6);
            int si = Array.FindIndex(args, a => string.Equals(a, "/smoke", StringComparison.OrdinalIgnoreCase));
            if (si >= 0 && si + 1 < args.Length) return Smoke.Run(args[si + 1]);
            // 프로그램을 지울 때 설치 파일이 부름 — 예약 정리 작업만 지우고 끝남
            if (args.Any(x => string.Equals(x, "/remove-task", StringComparison.OrdinalIgnoreCase))) { AutoClean.Disable(); return 0; }
            // 예약 정리 — 작업 스케줄러가 부름. 창 없이 정리하고 (켜 두었으면) 알림만 잠깐 띄우고 끝남
            if (args.Any(x => string.Equals(x, AutoClean.Arg, StringComparison.OrdinalIgnoreCase)))
            {
                using (var once = new Mutex(false, "Local\\FeatherClean-AutoClean-" + Environment.UserName))
                {
                    if (!once.WaitOne(0)) return 0;
                    Log.Write("예약 정리 시작 v" + MainWindow.Version);
                    var freed = AutoClean.Run();
                    AutoClean.ShowNotice(freed);
                    once.ReleaseMutex();
                }
                return 0;
            }

            bool first;
            var mutex = new Mutex(true, "Local\\FeatherClean-" + Environment.UserName, out first);
            if (!first)
            {
                // 관리자 권한으로 다시 열 때는 앞 창이 닫히길 잠깐 기다림
                if (page != null)
                {
                    try { first = mutex.WaitOne(8000); } catch (AbandonedMutexException) { first = true; }
                }
                if (!first) { BringOtherToFront(); return 0; }
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) => { Log.Write("화면 오류: " + e.Exception); e.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("치명적 오류: " + e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (s, e) => { Log.Write("작업 오류: " + e.Exception.Message); e.SetObserved(); };
            Theme.Init(Settings.Theme);
            Log.Write("시작 v" + MainWindow.Version + (Env.IsAdmin ? " (관리자)" : ""));
            var state = new AppState();
            var w = new MainWindow(state, page ?? "home");
            w.ContentRendered += (s, e) => state.ScanAll();
            app.Run(w);
            GC.KeepAlive(mutex);
            return 0;
        }

        private static void BringOtherToFront()
        {
            try
            {
                var me = Process.GetCurrentProcess();
                foreach (var p in Process.GetProcessesByName(me.ProcessName))
                {
                    if (p.Id == me.Id || p.MainWindowHandle == IntPtr.Zero) continue;
                    if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9);
                    SetForegroundWindow(p.MainWindowHandle);
                    break;
                }
            }
            catch { }
        }
    }

    /// <summary>
    /// 자동 점검 (CI) — 시험 자료로 모든 화면을 밝게·어둡게 찍고, 실제 PC를 읽기만 하는 검사를 돌려 기록함.
    /// 아무것도 지우거나 바꾸지 않음.
    /// </summary>
    public static class Smoke
    {
        private static readonly StringBuilder L = new StringBuilder();
        private static int _fails;
        private static string _out;

        public static int Run(string outDir)
        {
            _out = Path.GetFullPath(outDir);
            Directory.CreateDirectory(_out);
            AppPaths.DataDir = Path.Combine(_out, "data");
            Log.Path = Path.Combine(_out, "app-log.txt");
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { Line("화면 오류: " + e.Exception); _fails++; e.Handled = true; };
            app.Startup += (s, e) =>
            {
                try
                {
                    Theme.Init("light");
                    if (Theme.StyleError != null) Fail("모양 사전: " + Theme.StyleError);
                    Check("글꼴 등록", Theme.Body.Source.Contains("NanumGothic"));
                    Check("마스코트 그림", Emo.Src("m-happy") != null && Emo.Src("m-search") != null);
                    Check("이모지 그림", new[] { "broom", "package", "rocket", "memory", "chart", "scroll", "bank" }.All(n => Emo.Src(n) != null));
                    DemoData.SeedHistory();
                    var state = DemoData.Make();
                    var w = new MainWindow(state, "home") { Left = 0, Top = 0, Width = 1240, Height = 820, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual };
                    w.Show();
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
                    timer.Tick += (s2, e2) =>
                    {
                        timer.Stop();
                        try { Shoot(w, state); } catch (Exception ex) { Fail("촬영 오류: " + ex); }
                        try { SelfTests(); } catch (Exception ex) { Fail("자체 시험 오류: " + ex); }
                        try { RealScan(w); } catch (Exception ex) { Fail("실제 검사 오류: " + ex); }
                        try { ScanAllTest(); } catch (Exception ex) { Fail("홈 전체 검사 오류: " + ex); }
                        Line(_fails == 0 ? "결과: 모두 통과" : "결과: 실패 " + _fails + "건");
                        File.WriteAllText(Path.Combine(_out, "smoke.log"), L.ToString(), Encoding.UTF8);
                        app.Shutdown(_fails == 0 ? 0 : 1);
                    };
                    timer.Start();
                }
                catch (Exception ex)
                {
                    Fail("시작 오류: " + ex);
                    File.WriteAllText(Path.Combine(_out, "smoke.log"), L.ToString(), Encoding.UTF8);
                    app.Shutdown(5);
                }
            };
            int code = app.Run();
            Console.WriteLine(L.ToString());
            return code;
        }

        private static void Line(string s) { L.AppendLine(s); }
        private static void Fail(string s) { _fails++; L.AppendLine("실패 ✗ " + s); }
        private static void Check(string what, bool ok) { if (ok) L.AppendLine("통과 ✓ " + what); else Fail(what); }

        private static void Pump()
        {
            for (int i = 0; i < 3; i++)
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        }

        private static void Save(FrameworkElement el, double w, double h, string name)
        {
            try
            {
                el.Measure(new Size(w, h));
                el.Arrange(new Rect(0, 0, w, h));
                el.UpdateLayout();
                Pump();
                var rtb = new RenderTargetBitmap((int)Math.Ceiling(w), (int)Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(Theme.B(Theme.Back), null, new Rect(0, 0, w, h));
                    dc.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
                }
                rtb.Render(dv);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs = File.Create(Path.Combine(_out, name + ".png"))) enc.Save(fs);
                Line("그림 " + name);
            }
            catch (Exception ex) { Fail("그림 " + name + ": " + ex.Message); }
        }

        private static void Page(MainWindow w, string id, string name)
        {
            w.Navigate(id);
            Pump();
            // CI 화면이 작아 창이 줄어들 수 있으므로 내용을 창에서 떼어 1240×820 크기로 찍음
            var root = (FrameworkElement)w.Content;
            w.Content = null;
            var holder = new Border { Child = root, Width = 1240, Height = 820, Background = Theme.B(Theme.Back) };
            TextElement.SetFontFamily(holder, Theme.Body);
            TextOptions.SetTextFormattingMode(holder, TextFormattingMode.Ideal);
            Save(holder, 1240, 820, name);
            holder.Child = null;
            w.Content = root;
        }

        /// <summary>창 밖 대화상자는 내용만 떼어 찍음</summary>
        private static void Dlg(Dialog d, string name)
        {
            var card = (FrameworkElement)d.Content;
            d.Content = null;
            var holder = new Border { Child = card, Width = d.Width, Background = Theme.B(Theme.Back) };
            TextElement.SetFontFamily(holder, Theme.Body);
            TextOptions.SetTextFormattingMode(holder, TextFormattingMode.Ideal);
            holder.Measure(new Size(d.Width, double.PositiveInfinity));
            Save(holder, d.Width, Math.Ceiling(holder.DesiredSize.Height), name);
            d.Close();
        }

        private static void Shoot(MainWindow w, AppState state)
        {
            foreach (var mode in new[] { "light", "dark" })
            {
                Theme.Init(mode);
                w.RebuildAll();
                Pump();
                int n = 1;
                foreach (var id in MainWindow.Order)
                {
                    if (id == "space") SpacePage.Tab = 0;
                    Page(w, id, mode + "-" + (n++).ToString("00") + "-" + id);
                }
                if (mode == "light")
                {
                    AppsPage.Filter = "security";
                    Page(w, "apps", "light-21-apps-security");
                    AppsPage.Filter = "all";
                    SpacePage.Tab = 1; Page(w, "space", "light-22-space-big");
                    SpacePage.Tab = 2; Page(w, "space", "light-23-space-dups");
                    SpacePage.Tab = 0;
                    state.LastNote = "추천대로 정리함 — 9.8GB 확보 · 시작프로그램 5개 끔";
                    Page(w, "home", "light-24-home-note");
                    state.LastNote = null;
                    state.ScanningJunk = true; state.ScanningRunning = true;
                    Page(w, "home", "light-25-home-scanning");
                    state.ScanningJunk = false; state.ScanningRunning = false;
                    // 보안 프로그램 화면 아래쪽(남은 흔적·문제 고치기)도 보이게 — 설치된 보안 프로그램만 잠시 뺌
                    var allApps = state.Apps;
                    state.Apps = allApps.Where(a => !a.IsSecurityModule || a.Name.StartsWith("AhnLab")).ToList();
                    Page(w, "security", "light-26-security-traces");
                    state.Apps = allApps;
                    BrowserPage.Tab = 1;
                    Page(w, "browser", "light-27-browser-extensions");
                    BrowserPage.Tab = 0;

                    Dlg(SandboxDialog.Make(w), "light-31-dialog-sandbox");
                    var info = state.Info;
                    state.Demo = false;
                    state.Info = new SysInfo { Edition = "Core", Os = "Windows 11 Home" };
                    if (!File.Exists(Path.Combine(Environment.SystemDirectory, "WindowsSandbox.exe"))) Dlg(SandboxDialog.Make(w), "light-32-dialog-sandbox-home");
                    state.Info = info;
                    state.Demo = true;
                    var apps = state.Apps.Where(a => a.IsSecurityModule).Take(4).ToList();
                    var ud = new UninstallDialog(w, apps, true);
                    ud.ShowDoneForSmoke(new List<Leftovers.Item>
                    {
                        new Leftovers.Item { Path = @"C:\Program Files (x86)\RaonSecure\TouchEn nxKey", Size = 3 * 1024 * 1024 },
                        new Leftovers.Item { Path = @"C:\ProgramData\IPinside_LWS", Size = 12 * 1024 * 1024 },
                    });
                    Dlg(ud, "light-33-dialog-uninstall-done");
                    state.LastNote = null;
                    Dlg(Ask.MakeConfirm("trash", "4개 프로그램을 지울까요?", null, apps.Select(a => a.Name + " — " + Fmt.Size(a.Size)).ToList(), "지우기", true,
                        "각 프로그램의 제거 프로그램을 차례로 실행함. 끝난 뒤 남은 폴더를 찾아 보여 줌"), "light-34-dialog-confirm");
                }
            }
            Theme.Init("light");
            w.RebuildAll();
        }

        // ───── 판단 규칙·명령 해석 시험 (PC를 바꾸지 않음) ─────
        private static void SelfTests()
        {
            Line("── 자체 시험");
            Func<string, string, int> app = (n, p) => Kb.Match(Kb.Apps, n, p, null).Priority;
            Check("규칙: 안랩 세이프 트랜잭션 = 보안 모듈 2순위", app("AhnLab Safe Transaction", "AhnLab, Inc.") == 2);
            Check("규칙: 델피노는 전자서명 설명(위즈베라 통합 설치 관리로 잘못 나오지 않음)", Kb.Match(Kb.Apps, "Delfino G3 (x64)", "Wizvera", null).Role.Contains("전자서명"));
            Check("규칙: 회사 DRM = 유지", app("Fasoo DRM Client", "Fasoo") == 9);
            Check("규칙: 터치엔 = 보안 모듈", Kb.Match(Kb.Apps, "TouchEn nxKey", "RaonSecure", null).Tag == Kb.SecurityTag);
            Check("규칙: 시작프로그램 스팀 = 끄기 권장", Kb.Match(Kb.Startup, "Steam", "Valve", null).Priority == 2);
            Check("규칙: 원드라이브 = 유지", Kb.Match(Kb.Startup, "OneDrive", "Microsoft", null).Priority == 9);

            string f, a;
            CmdLine.Split("\"C:\\Program Files\\X\\unins000.exe\" /LOG", out f, out a);
            Check("명령 해석: 따옴표 경로", f == "C:\\Program Files\\X\\unins000.exe" && a == "/LOG");
            CmdLine.Split("MsiExec.exe /I{12345678-1234-1234-1234-123456789012}", out f, out a);
            Check("명령 해석: msiexec", f.Equals("MsiExec.exe", StringComparison.OrdinalIgnoreCase));
            var msi = Uninstaller.MakePlan(new InstalledApp { Name = "t", UninstallString = "MsiExec.exe /I{12345678-1234-1234-1234-123456789012}" }, true);
            Check("제거 계획: MsiExec /I → /x 로 고침", msi.File == "msiexec.exe" && msi.Args.StartsWith("/x {12345678") && msi.Args.Contains("/passive"));
            var inno = Uninstaller.MakePlan(new InstalledApp { Name = "t", UninstallString = "\"C:\\Program Files\\X\\unins000.exe\"" }, true);
            Check("제거 계획: Inno 조용히", inno.Quiet && inno.Args.Contains("/SILENT"));
            var loud = Uninstaller.MakePlan(new InstalledApp { Name = "t", UninstallString = "\"C:\\Program Files\\X\\uninstall.exe\"" }, true);
            Check("제거 계획: 모르는 제거기는 그대로", !loud.Quiet && loud.File.EndsWith("uninstall.exe"));

            var nsisDir = Path.Combine(_out, "nsis-test");
            Directory.CreateDirectory(nsisDir);
            var nsisExe = Path.Combine(nsisDir, "uninst.exe");
            File.WriteAllBytes(nsisExe, Encoding.ASCII.GetBytes("MZ" + new string('\0', 300) + "<description>Nullsoft Install System v3.08</description>"));
            var nsis = Uninstaller.MakePlan(new InstalledApp { Name = "t", UninstallString = "\"" + nsisExe + "\"" }, true);
            Check("제거 계획: NSIS는 /S로 조용히", nsis.Quiet && nsis.Args == "/S");
            var nsisLoud = Uninstaller.MakePlan(new InstalledApp { Name = "t", UninstallString = "\"" + nsisExe + "\"" }, false);
            Check("제거 계획: '조용히' 끄면 NSIS도 창 띄움", !nsisLoud.Quiet && nsisLoud.Args == "");
            SecurityKeep.Set("시험 보안 프로그램", true);
            bool kept = SecurityKeep.Has("시험 보안 프로그램");
            SecurityKeep.Set("시험 보안 프로그램", false);
            Check("업무용 남기기 저장·해제", kept && !SecurityKeep.Has("시험 보안 프로그램"));
            var pki = Path.Combine(_out, "pki-test", "Vendor", "NPKI");
            Directory.CreateDirectory(pki);
            var plain = Path.Combine(_out, "pki-test", "Plain");
            Directory.CreateDirectory(plain);
            File.WriteAllText(Path.Combine(plain, "a.dll"), "x");
            Check("보안 폴더: 인증서 폴더(NPKI)가 든 곳은 건드리지 않음", SecurityTraces.HoldsCertificates(Path.GetDirectoryName(pki)) && !SecurityTraces.HoldsCertificates(plain));
            Check("규칙: 회사 DRM(Document SAFER)은 보안 모듈 아님", Kb.Match(Kb.Apps, "MarkAny Document SAFER", "MarkAny", null).Priority == 9);

            NewFeatureTests();

            Check("크기 표기", Fmt.Size(1536L * 1024 * 1024).Contains("1.5") && Fmt.Size(0) != null);
            var x = new XxHash64();
            var data = Encoding.ASCII.GetBytes("abc");
            x.Update(data, 0, data.Length);
            Check("xxHash64(\"abc\") = 44BC2CF5AD770999", x.Digest() == 0x44BC2CF5AD770999UL && XxHash64.Hash(data, 0, 3) == 0x44BC2CF5AD770999UL);

            // 중복 파일 찾기 — 임시 폴더에 직접 만든 파일로
            var dir = Path.Combine(_out, "dup-test");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(Path.Combine(dir, "a"));
            Directory.CreateDirectory(Path.Combine(dir, "b"));
            var rnd = new Random(7);
            var big = new byte[3 * 1024 * 1024 + 123];
            rnd.NextBytes(big);
            File.WriteAllBytes(Path.Combine(dir, "a", "same.bin"), big);
            File.WriteAllBytes(Path.Combine(dir, "b", "same (1).bin"), big);
            var near = (byte[])big.Clone();
            near[near.Length / 2] ^= 0xFF; // 가운데 한 바이트만 다름 → 앞뒤 비교로는 못 거름
            File.WriteAllBytes(Path.Combine(dir, "b", "near.bin"), near);
            var other = new byte[big.Length];
            rnd.NextBytes(other);
            File.WriteAllBytes(Path.Combine(dir, "b", "other.bin"), other);
            var o = new DupFinder.Options { MinSize = 1024 };
            o.Roots.Add(dir);
            var sw = Stopwatch.StartNew();
            var groups = DupFinder.Find(o, null, CancellationToken.None);
            Line("중복 시험 " + sw.ElapsedMilliseconds + "ms · 묶음 " + groups.Count + " · " + string.Join(" / ", groups.Select(g => string.Join(", ", g.Files.Select(z => Path.GetFileName(z.Path))))));
            Check("중복: 같은 파일 2개만 한 묶음", groups.Count == 1 && groups[0].Files.Count == 2 && groups[0].Files.All(z => z.Path.Contains("same")));
            Check("중복: 바이트 비교", DupFinder.SameBytes(Path.Combine(dir, "a", "same.bin"), Path.Combine(dir, "b", "same (1).bin")) && !DupFinder.SameBytes(Path.Combine(dir, "a", "same.bin"), Path.Combine(dir, "b", "near.bin")));
            if (groups.Count == 1) Check("중복: 이름에 (1) 붙은 쪽을 사본으로", groups[0].Files.First(z => z.Advice == DupAdvice.Keep).Path.EndsWith("same.bin"));
        }

        // ───── 새 기능(쿠키·확장·업데이트·메뉴·예약 정리) 시험 — CI 컴퓨터에서 만든 시험 자료로만 ─────
        private static void NewFeatureTests()
        {
            Line("── 새 기능 시험");
            // JSON
            var j = MiniJson.Object("{\"a\":{\"b\":[1,2,{\"c\":\"\\uD55C\\uAE00\"}]},\"t\":true,\"n\":null,\"x\":-1.5e2}");
            Check("JSON 읽기", j != null && MiniJson.Str(((List<object>)MiniJson.Get(j, "a.b"))[2], "c") == "한글" && MiniJson.Bool(j, "t") == true && MiniJson.Num(j, "x") == -150);

            // 쿠키 사이트 묶기
            Check("쿠키: 사이트 묶기", CookieCleaner.SiteOf(".mail.google.com") == "google.com" && CookieCleaner.SiteOf("www.hometax.go.kr") == "hometax.go.kr"
                && CookieCleaner.SiteOf(".yu.ac.kr") == "yu.ac.kr" && CookieCleaner.SiteOf("www.gov.kr") == "gov.kr" && CookieCleaner.SiteOf("localhost") == "localhost" && CookieCleaner.SiteOf("192.168.0.1") == "192.168.0.1");
            Check("조사 고르기", Fmt.J("크롬", "이", "가") == "크롬이" && Fmt.J("엣지", "이", "가") == "엣지가" && Fmt.J("파이어폭스", "이", "가") == "파이어폭스가");

            // 쿠키 지우기 — 윈도우 내장 SQLite로 시험 쿠키 파일을 만들어 지우고 되돌림
            if (Sqlite.Available)
            {
                try
                {
                    var prof = new BrowserProfile { Browser = "chrome", BrowserName = "크롬", Process = "featherclean-test-none", Exe = "chrome.exe", Scheme = "chrome", DirName = "Default", Dir = Path.Combine(_out, "cookie-test", "Default") };
                    Directory.CreateDirectory(Path.Combine(prof.Dir, "Network"));
                    var file = Path.Combine(prof.Dir, "Network", "Cookies");
                    if (File.Exists(file)) File.Delete(file);
                    using (var db = Sqlite.Open(file, true, true))
                    {
                        db.Exec("CREATE TABLE cookies (host_key TEXT NOT NULL, name TEXT NOT NULL, value TEXT)");
                        foreach (var h in new[] { ".google.com", "accounts.google.com", ".doubleclick.net", ".naver.com", "ads.example.co.kr" })
                            for (int i = 0; i < 3; i++) db.Exec("INSERT INTO cookies VALUES (?1, ?2, 'v')", h, "c" + i);
                    }
                    var rep = CookieCleaner.Scan(new List<BrowserProfile> { prof });
                    Check("쿠키: 사이트별로 셈 (" + string.Join(", ", rep.Sites.Select(x => x.Site + " " + x.Count)) + ")", rep.Sources[0].Error == null && rep.Total == 15 && rep.Sites.First(x => x.Site == "google.com").Count == 6);
                    string err, bak;
                    int n = CookieCleaner.Clean(prof, new HashSet<string>(new[] { "google.com", "naver.com" }, StringComparer.OrdinalIgnoreCase), out err, out bak);
                    var after = CookieCleaner.Scan(new List<BrowserProfile> { prof });
                    Check("쿠키: 남길 사이트만 남김 (지운 " + n + "개" + (err != null ? ", " + err : "") + ")", err == null && n == 6 && after.Total == 9 && after.Sites.All(x => x.Site == "google.com" || x.Site == "naver.com"));
                    Check("쿠키: 지우기 전 백업", bak != null && File.Exists(Path.Combine(bak, "Cookies")));
                    var rerr = CookieCleaner.Restore(bak);
                    Check("쿠키: 백업으로 되돌림", rerr == null && CookieCleaner.Scan(new List<BrowserProfile> { prof }).Total == 15);
                }
                catch (Exception ex) { Fail("쿠키 시험: " + ex); }
            }
            else Line("이 CI에는 winsqlite3이 없어 쿠키 시험을 건너뜀");

            // 확장 프로그램 — 시험 프로필
            try
            {
                var dir = Path.Combine(_out, "ext-test", "Default");
                var id = "abcdefghijklmnopabcdefghijklmnop";
                var vdir = Path.Combine(dir, "Extensions", id, "1.2.3_0");
                Directory.CreateDirectory(Path.Combine(vdir, "_locales", "ko"));
                File.WriteAllText(Path.Combine(vdir, "manifest.json"), "{\"name\":\"__MSG_appName__\",\"version\":\"1.2.3\",\"default_locale\":\"en\",\"chrome_settings_overrides\":{\"search_provider\":{\"name\":\"x\"}},\"host_permissions\":[\"<all_urls>\"]}");
                File.WriteAllText(Path.Combine(vdir, "_locales", "ko", "messages.json"), "{\"appName\":{\"message\":\"시험 확장\"}}", new UTF8Encoding(true));
                File.WriteAllText(Path.Combine(dir, "Preferences"), "{\"extensions\":{}}");
                File.WriteAllText(Path.Combine(dir, "Secure Preferences"), "{\"extensions\":{\"settings\":{\"" + id + "\":{\"location\":4,\"from_webstore\":false,\"state\":0,\"install_time\":\"13300000000000000\"}}}}");
                var prof = new BrowserProfile { Browser = "chrome", BrowserName = "크롬", Process = "chrome", Exe = "chrome.exe", Scheme = "chrome", DirName = "Default", Dir = dir };
                var ex = ExtensionScanner.Scan(new List<BrowserProfile> { prof });
                var e = ex.FirstOrDefault();
                Check("확장: 이름(_locales)·꺼짐·스토어 밖·검색 바꿈 읽기", e != null && e.Name == "시험 확장" && !e.Enabled && !e.FromStore && e.ChangesSearch && e.AllSites && e.Level == 0 && e.Installed.Year == 2022);
            }
            catch (Exception ex) { Fail("확장 시험: " + ex); }

            // winget 표 읽기 — 한국어·영어, '<' 버전, 잘린 ID, 요약 줄
            var ko = "   - \r   \\ \r이름                      ID                          버전          사용 가능      원본\n" +
                     "-----------------------------------------------------------------------------------------------\n" +
                     "Google Chrome             Google.Chrome               131.0.6778.86 131.0.6778.140 winget\n" +
                     "카카오톡                  Kakao.KakaoTalk             4.2.1.4089    4.2.3.4120     winget\n" +
                     "Zoom Workplace            Zoom.Zoom                   < 6.2.0       6.3.0.52884    winget\n" +
                     "Microsoft Visual C++ 20…  Microsoft.VCRedist.2015+.x… 14.38.33135.0 14.42.34433.0  winget\n" +
                     "4개 업그레이드를 사용할 수 있습니다.\n";
            var up = Winget.Parse(ko);
            Check("winget 표(한국어) 읽기: " + string.Join(" / ", up.Select(u => u.Id + " " + u.Current + "→" + u.Available)),
                up.Count == 4 && up[1].Name == "카카오톡" && up[1].Id == "Kakao.KakaoTalk" && up[2].Current == "< 6.2.0" && up[3].Truncated && !up[0].Truncated && up[0].Source == "winget");
            var en = "Name               Id                    Version   Available Source\n----------------------------------------------------------------\nNotepad++ (64-bit) Notepad++.Notepad++   8.7.1     8.7.4     winget\n1 upgrades available.\n";
            var up2 = Winget.Parse(en);
            Check("winget 표(영어) 읽기", up2.Count == 1 && up2[0].Name == "Notepad++ (64-bit)" && up2[0].Id == "Notepad++.Notepad++" && up2[0].Available == "8.7.4");
            Check("winget 표: 업데이트 없음", Winget.Parse("사용 가능한 업그레이드를 찾을 수 없습니다.\n").Count == 0);

            // 오른쪽 클릭 메뉴 — 이 사용자 설정에 시험 명령을 만들어 끄고 켬
            try
            {
                const string verbPath = @"Software\Classes\*\shell\FeatherCleanSmoke";
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(verbPath))
                {
                    k.SetValue("", "깃털 시험 메뉴");
                    using (var c = k.CreateSubKey("command")) c.SetValue("", "\"" + Path.Combine(Environment.SystemDirectory, "notepad.exe") + "\" \"%1\"");
                }
                var menus = ContextMenus.Scan();
                var m = menus.FirstOrDefault(x => x.Name == "깃털 시험 메뉴");
                Check("메뉴: 시험 명령 찾음 (전체 " + menus.Count + "개, Windows 기본 " + menus.Count(x => x.IsWindows) + "개)", m != null && m.Enabled && m.Where.Contains("파일"));
                if (m != null)
                {
                    var e1 = ContextMenus.SetEnabled(m, false);
                    var m2 = ContextMenus.Scan().FirstOrDefault(x => x.Name == "깃털 시험 메뉴");
                    Check("메뉴: 끄기 (LegacyDisable)", e1 == null && m2 != null && !m2.Enabled);
                    var e2 = ContextMenus.SetEnabled(m2, true);
                    var m3 = ContextMenus.Scan().FirstOrDefault(x => x.Name == "깃털 시험 메뉴");
                    Check("메뉴: 다시 켜기", e2 == null && m3 != null && m3.Enabled);
                }
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(verbPath, false);
                var fake = new MenuEntry { Key = "x|t", Clsid = "{00000000-0000-0000-0000-0000FEA7C1EA}", Name = "시험 셸 확장" };
                var b1 = ContextMenus.SetEnabled(fake, false);
                bool blocked;
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked")) blocked = k != null && k.GetValue(fake.Clsid) != null;
                var b2 = ContextMenus.SetEnabled(fake, true);
                bool unblocked;
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked")) unblocked = k == null || k.GetValue(fake.Clsid) == null;
                Check("메뉴: 셸 확장 끄고 켜기 (Blocked)", b1 == null && b2 == null && blocked && unblocked);
            }
            catch (Exception ex) { Fail("메뉴 시험: " + ex); }

            // 예약 정리 — 작업 등록 → 읽기 → 지우기
            try
            {
                var xml = AutoClean.TaskXml(false, @"C:\Program Files\X & Y\FeatherClean.exe");
                Check("예약 정리: 작업 XML (경로 이스케이프·매달 1일)", xml.Contains("X &amp; Y") && xml.Contains("<Day>1</Day>") && xml.Contains("<Arguments>/autoclean</Arguments>"));
                var err = AutoClean.Enable(true);
                var st = AutoClean.Read();
                Check("예약 정리: 작업 등록 (" + (err ?? "다음 " + st.Next.ToString("yyyy-MM-dd HH:mm")) + ")", err == null && st.On && st.Weekly && st.Next > DateTime.Now && st.Next.DayOfWeek == DayOfWeek.Monday);
                var derr = AutoClean.Disable();
                Check("예약 정리: 작업 지우기", derr == null && !AutoClean.Read().On);
                var plan = AutoClean.Plan();
                Line("예약 정리 대상: " + (plan.Count == 0 ? "없음" : string.Join(", ", plan.Select(x => x.Name + " " + Fmt.Size(x.Size)))));
                Check("예약 정리: 휴지통·다운로드·관리자 항목은 넣지 않음", plan.All(x => AutoClean.Items.Contains(x.Id) && !x.NeedsAdmin && !x.ToRecycle));
            }
            catch (Exception ex) { Fail("예약 정리 시험: " + ex); }
        }

        // ───── 실제 PC 읽기 (CI 컴퓨터) — 바꾸는 작업은 하지 않음 ─────
        private static void RealScan(MainWindow w)
        {
            Line("── 실제 검사 (읽기만 함)");
            var s = new AppState();
            Exception err = null;
            var t = Task.Run(() =>
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    s.Info = SysInfo.Read();
                    Line("PC 정보 " + sw.ElapsedMilliseconds + "ms · " + s.Info.Os + " " + s.Info.Edition + " " + s.Info.OsVersion + " · " + s.Info.Cpu + " · RAM " + Fmt.Size(s.Info.RamTotal) + " · 드라이브 " + string.Join(", ", s.Info.Drives.Select(d => d.Letter + " " + d.Kind + " " + Fmt.Size(d.Free) + "/" + Fmt.Size(d.Total))));
                    sw.Restart(); s.Apps = AppScanner.Scan();
                    Line("프로그램 " + sw.ElapsedMilliseconds + "ms · " + s.Apps.Count + "개 (스토어 " + s.Apps.Count(a => a.IsStoreApp) + ", 잔재 " + s.Apps.Count(a => a.IsOrphan) + ")");
                    foreach (var grp in s.Apps.GroupBy(a => a.Priority).OrderBy(g => g.Key))
                        Line("  " + Kb.AppPriorityLabel(grp.Key) + " " + grp.Count() + ": " + string.Join(", ", grp.Take(12).Select(a => a.Name)));
                    sw.Restart(); s.Startups = StartupScanner.Scan(true, true, s.Apps);
                    Line("켜질 때 " + sw.ElapsedMilliseconds + "ms · " + s.Startups.Count + "개 (" + string.Join(", ", s.Startups.GroupBy(x => x.KindLabel).Select(g => g.Key + " " + g.Count())) + ")");
                    foreach (var x in s.Startups.Where(x => x.Kind != StartupKind.Service || x.Priority != 0).Take(40))
                        Line("  [" + x.KindLabel + "] " + x.Name + " · " + (x.Enabled ? "켜짐" : "꺼짐") + " · " + Kb.StartupPriorityLabel(x.Priority) + " · 소속 " + x.Owner + (x.Missing ? " · 잔재" : ""));
                    sw.Restart(); s.Running = RunningScanner.Scan(s.Apps, s.Startups, 500);
                    Line("떠 있는 것 " + sw.ElapsedMilliseconds + "ms · " + s.Running.Count + "묶음");
                    foreach (var g in s.Running.Take(15))
                        Line("  " + g.Name + " · " + Fmt.Size(g.Memory) + " · CPU " + Fmt.Percent(g.Cpu) + " · " + g.HowStarted + " · " + g.Role);
                    sw.Restart();
                    var junk = JunkCatalog.Build(s.Apps);
                    Parallel.ForEach(junk, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j => JunkCatalog.Measure(j));
                    foreach (var j in junk) if (j.Blocked || !j.HasAnything) j.Checked = false;
                    s.Junk = junk;
                    Line("청소 " + sw.ElapsedMilliseconds + "ms · " + Fmt.Size(s.JunkAll) + " · " + string.Join(", ", junk.Where(j => j.HasAnything || j.Blocked).Select(j => j.Name + " " + (j.Blocked ? "(권한)" : Fmt.Size(j.Size)))));
                    sw.Restart();
                    s.Space = SpaceScanner.Scan(AppPaths.User, 100, null, CancellationToken.None);
                    Line("공간(사용자 폴더) " + sw.ElapsedMilliseconds + "ms · 파일 " + s.Space.Files + " · " + Fmt.Size(s.Space.Root.Size) + " · 못 연 폴더 " + s.Space.Denied);
                    sw.Restart(); s.Traces = SecurityTraces.Scan(s.Apps, s.Startups);
                    Line("보안 흔적 " + sw.ElapsedMilliseconds + "ms · " + s.Traces.Count + "개" + (s.Traces.Count > 0 ? ": " + string.Join(", ", s.Traces.Select(x => x.KindLabel + " " + x.Title + " (" + x.Owner + ")")) : ""));
                    sw.Restart(); var profs = BrowserProfiles.All(); var exts = ExtensionScanner.Scan(profs);
                    Line("브라우저 프로필 " + profs.Count + "개 (" + string.Join(", ", profs.Select(x => x.Label)) + ") · 확장 " + exts.Count + "개 · " + sw.ElapsedMilliseconds + "ms");
                    foreach (var x in exts.Take(15)) Line("  [" + x.Profile.Label + "] " + x.Name + " v" + x.Version + " · 단계 " + x.Level + (x.Enabled ? "" : " · 꺼짐"));
                    sw.Restart(); var ck = CookieCleaner.Scan(profs);
                    Line("쿠키 " + sw.ElapsedMilliseconds + "ms · " + ck.Total + "개 · 사이트 " + ck.Sites.Count + " · " + string.Join(", ", ck.Sources.Select(x => x.Profile.Label + (x.Error == null ? " " + x.Count : " (" + x.Error + ")"))));
                    sw.Restart(); var mn = ContextMenus.Scan();
                    Line("오른쪽 클릭 메뉴 " + sw.ElapsedMilliseconds + "ms · " + mn.Count + "개: " + string.Join(", ", mn.Take(25).Select(x => x.Name + (x.IsWindows ? "(W)" : "") + "[" + string.Join("/", x.Where) + "]")));
                    Line("winget: " + (Winget.ExePath ?? "없음"));
                    if (Winget.ExePath != null)
                    {
                        sw.Restart();
                        var wr = Winget.Check(s.Apps, CancellationToken.None);
                        Line("업데이트 확인 " + sw.ElapsedMilliseconds + "ms · " + wr.Items.Count + "개" + (wr.Error != null ? " · " + wr.Error : "") + (wr.Items.Count > 0 ? ": " + string.Join(", ", wr.Items.Take(10).Select(u => u.Id + " " + u.Current + "→" + u.Available)) : ""));
                    }
                    var bf = FixTools.BrokenFilters();
                    Line("키보드·마우스 필터: 드라이버 없는 것 " + bf.Count + "개" + (bf.Count > 0 ? " (" + string.Join(", ", bf) + ")" : ""));
                    Line("샌드박스: " + Sandbox.StateText(Sandbox.Check(s.Info)));
                    foreach (var f in s.Findings()) Line("  진단 [" + f.Level + "] " + f.Title + " — " + f.Detail);
                }
                catch (Exception ex) { err = ex; }
            });
            while (!t.IsCompleted) { Pump(); Thread.Sleep(50); }
            if (err != null) { Fail("실제 검사: " + err); return; }
            Check("실제: 프로그램 목록 읽음", s.Apps != null && s.Apps.Count > 3);
            Check("실제: 시작프로그램 목록 읽음", s.Startups != null && s.Startups.Count > 0);
            Check("실제: 실행 중인 프로그램 읽음", s.Running != null);
            Check("실제: 청소 항목 잼", s.Junk != null && s.Junk.Count > 10);

            // 실제 자료로도 찍어 봄 — 상태만 바꿔 끼움
            var demo = w.S;
            Copy(s, demo);
            int n = 1;
            foreach (var id in new[] { "home", "clean", "apps", "running", "startup", "security" })
                Page(w, id, "real-" + (n++).ToString("00") + "-" + id);
        }

        /// <summary>
        /// 홈 화면이 실제로 쓰는 ScanAll 그대로 돌려, 모든 '검사 중' 표시가 끝나는지 확인
        /// (0.1.9까지 청소·실행 중 검사가 시작조차 안 해 홈 카드 2개가 '확인 중'에서 멈춘 문제 — 다시 생기지 않게)
        /// </summary>
        private static void ScanAllTest()
        {
            Line("── 홈 전체 검사 (ScanAll)");
            var st = new AppState();
            var sw = Stopwatch.StartNew();
            st.ScanAll();
            Func<bool> busy = () => st.ScanningApps || st.ScanningStartup || st.ScanningJunk || st.ScanningRunning || st.ScanningSecurity;
            while (busy() && sw.Elapsed.TotalSeconds < 300) { Pump(); Thread.Sleep(100); }
            Line("걸린 시간 " + sw.ElapsedMilliseconds + "ms · 청소 " + (st.Junk == null ? "없음" : st.Junk.Count + "항목") + " · 실행 중 " + (st.Running == null ? "없음" : st.Running.Count + "묶음") + " · 보안 흔적 " + (st.Traces == null ? "없음" : st.Traces.Count + "개"));
            Check("홈 전체 검사: '검사 중' 표시가 모두 꺼짐", !busy());
            Check("홈 전체 검사: 청소·실행 중 결과가 채워짐", st.Junk != null && st.Running != null && st.Traces != null);
            // 다시 검사(F5)도 끝나는지
            sw.Restart();
            st.ScanAll();
            while (busy() && sw.Elapsed.TotalSeconds < 300) { Pump(); Thread.Sleep(100); }
            Check("홈 전체 검사: 두 번째도 끝남 (" + sw.ElapsedMilliseconds + "ms)", !busy());
        }

        private static void Copy(AppState from, AppState to)
        {
            to.Info = from.Info; to.Apps = from.Apps; to.Startups = from.Startups; to.Running = from.Running; to.Junk = from.Junk; to.Traces = from.Traces;
            to.Space = from.Space; to.Dups = null; to.LastNote = null;
        }
    }
}
