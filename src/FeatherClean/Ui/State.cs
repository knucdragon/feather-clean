using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using FeatherClean.Core;

namespace FeatherClean.Ui
{
    /// <summary>검사 결과를 한곳에 모음. 검사는 뒤에서 하고, 끝나면 화면에 알림</summary>
    public sealed class AppState
    {
        public SysInfo Info;
        public List<InstalledApp> Apps;
        public List<StartupItem> Startups;
        public List<RunningGroup> Running;
        public List<JunkItem> Junk;
        public SpaceResult Space;
        public List<DupGroup> Dups;

        public bool ScanningApps, ScanningStartup, ScanningRunning, ScanningJunk, ScanningSpace, ScanningDups, ScanningSecurity;
        public List<SecurityTrace> Traces;  // 보안 프로그램이 남긴 인증서·폴더
        public List<MenuEntry> Menus;                 // 오른쪽 클릭 메뉴
        public List<BrowserProfile> Profiles;         // 브라우저 프로필
        public List<BrowserExtension> Extensions;     // 브라우저 확장 프로그램
        public CookieReport Cookies;                  // 사이트별 쿠키 (브라우저를 닫아야 읽힘 — 화면을 열 때 읽음)
        public UpdateReport Updates;                  // winget 업데이트 (인터넷을 씀 — 화면을 열 때 확인)
        public bool ScanningMenus, ScanningExtensions, ScanningCookies, ScanningUpdates;
        public CancellationTokenSource UpdateCts;
        public string SpaceProgress = "", DupProgress = "";
        public string LastNote;          // 홈 화면 띠에 보일 최근 결과
        public bool Demo;                // 화면 점검용 시험 자료
        public CancellationTokenSource SpaceCts, DupCts;

        public event Action Changed;
        public event Action ProgressChanged; // 용량·중복 검사 진행 글만 바뀔 때 (화면 전체를 다시 그리지 않음)
        private readonly System.Windows.Threading.Dispatcher _ui;

        public AppState()
        {
            _ui = Application.Current != null ? Application.Current.Dispatcher : System.Windows.Threading.Dispatcher.CurrentDispatcher;
        }

        public void Notify()
        {
            if (_ui.CheckAccess()) { var c = Changed; if (c != null) c(); }
            else _ui.BeginInvoke(new Action(Notify));
        }

        public void NotifyProgress()
        {
            if (_ui.CheckAccess()) { var c = ProgressChanged; if (c != null) c(); }
            else _ui.BeginInvoke(new Action(NotifyProgress));
        }

        public long JunkTotal { get { return Junk == null ? 0 : Junk.Where(j => j.Checked && !j.Blocked).Sum(j => j.Size); } }
        public long JunkAll { get { return Junk == null ? 0 : Junk.Where(j => !j.Blocked).Sum(j => j.Size); } }
        public int StartupRecommended { get { return Startups == null ? 0 : Startups.Count(s => s.Enabled && s.Priority == 2); } }
        public int StartupLeftovers { get { return Startups == null ? 0 : Startups.Count(s => s.Priority == 1); } }
        public int BackgroundCount { get { return Running == null ? 0 : Running.Count(g => g.Background); } }
        public long BackgroundMemory { get { return Running == null ? 0 : Running.Where(g => g.Background).Sum(g => g.Memory); } }
        /// <summary>백그라운드에 상주하면서 지우기 권장·안 쓰면 지우기·보안 모듈인 것 (홈 카드와 메뉴 숫자 공통)</summary>
        public int BackgroundToTidy { get { return Running == null ? 0 : Running.Count(g => g.Background && (g.Priority == 1 || g.Priority == 2 || g.Tag == Kb.SecurityTag)); } }

        /// <summary>'추천대로 한 번에 정리'에 넣는 것 — 홈 화면 숫자와 실제 정리 목록이 같도록 한곳에서 정함</summary>
        public List<JunkItem> RecommendedJunk()
        {
            if (Junk == null) return new List<JunkItem>();
            return Junk.Where(j => j.Safe && j.DefaultOn && j.HasAnything && !j.Blocked && (Env.IsAdmin || !j.NeedsAdmin)).ToList();
        }

        public List<StartupItem> RecommendedStartups()
        {
            if (Startups == null) return new List<StartupItem>();
            return Startups.Where(x => x.Enabled && x.Priority == 2 && (Env.IsAdmin || !x.NeedsAdmin)).ToList();
        }

        public List<StartupItem> RecommendedLeftovers()
        {
            if (Startups == null) return new List<StartupItem>();
            return Startups.Where(x => x.Priority == 1 && x.Missing && (Env.IsAdmin || !x.NeedsAdmin) && (x.Kind == StartupKind.Run || x.Kind == StartupKind.Folder)).ToList();
        }
        public int StartupOn { get { return Startups == null ? 0 : Startups.Count(s => s.Enabled && s.Kind != StartupKind.Service && s.Kind != StartupKind.Task); } }
        public int AppsRemovable { get { return Apps == null ? 0 : Apps.Count(a => a.Priority == 1 || a.Priority == 2); } }
        public int SecurityModules { get { return Apps == null ? 0 : Apps.Count(a => a.IsSecurityModule); } }
        /// <summary>업무용으로 남기기로 한 것을 뺀 보안 프로그램 (메뉴 숫자·홈 안내 공통)</summary>
        public List<InstalledApp> SecurityToRemove() { return Apps == null ? new List<InstalledApp>() : Apps.Where(a => a.IsSecurityModule && !SecurityKeep.Has(a.Name)).ToList(); }
        public int SecurityTraceCount { get { return Traces == null ? 0 : Traces.Count; } }

        /// <summary>뒤에서 검사 — 실패해도 '검사 중' 표시가 남지 않게 done을 꼭 부름</summary>
        private void Run(string what, Action work, Action done)
        {
            Task.Run(() =>
            {
                var sw = Stopwatch.StartNew();
                try { work(); }
                catch (Exception ex) { Log.Write(what + " 검사 실패: " + ex); }
                finally { try { done(); } catch { } }
                Log.Write(what + " 검사 " + sw.ElapsedMilliseconds + "ms");
                Notify();
            });
        }

        /// <summary>
        /// 처음 켤 때: PC 정보 → 프로그램 → 시작프로그램 → 청소·실행 중인 프로그램 순서로 (화면은 차례로 채워짐).
        /// 청소·실행 중 검사는 '검사 중' 표시를 먼저 켜 두고, 검사 함수는 그 표시를 다시 확인하지 않는 쪽(Start…)을 부름.
        /// (0.1.9까지는 표시를 먼저 켠 뒤 Rescan…을 불러, Rescan…이 '이미 검사 중'으로 보고 그냥 돌아가 버림 → 홈 카드 2개가 '확인 중'에서 멈춤)
        /// </summary>
        public void ScanAll()
        {
            if (Demo || ScanningApps || ScanningStartup) return; // 이미 살펴보는 중
            bool junk = !ScanningJunk, running = !ScanningRunning;
            ScanningApps = ScanningStartup = true;
            if (junk) ScanningJunk = true;
            if (running) ScanningRunning = true;
            Notify();
            Task.Run(() =>
            {
                try { Info = SysInfo.Read(); } catch (Exception ex) { Log.Write("PC 정보 실패: " + ex.Message); }
                Notify();
                try { Apps = AppScanner.Scan(); } catch (Exception ex) { Log.Write("프로그램 검사 실패: " + ex); if (Apps == null) Apps = new List<InstalledApp>(); }
                ScanningApps = false; Notify();
                try { Startups = StartupScanner.Scan(true, true, Apps); } catch (Exception ex) { Log.Write("시작프로그램 검사 실패: " + ex); if (Startups == null) Startups = new List<StartupItem>(); }
                ScanningStartup = false; Notify();
                if (junk) StartJunk();
                if (running) StartRunning();
                StartSecurity();
                StartMenus();
                StartExtensions();
            });
        }

        public void RescanApps()
        {
            if (Demo || ScanningApps) return;
            ScanningApps = true; Notify();
            Run("프로그램", () =>
            {
                var apps = AppScanner.Scan();
                Apps = apps;
                var st = Startups;
                if (st != null) foreach (var s in st) StartupScanner.Classify(s, apps);
                try { Traces = SecurityTraces.Scan(apps, Startups); } catch (Exception ex) { Log.Write("보안 흔적 실패: " + ex.Message); }
            }, () => ScanningApps = false);
        }

        public void RescanStartup()
        {
            if (Demo || ScanningStartup) return;
            ScanningStartup = true; Notify();
            Run("시작프로그램", () =>
            {
                Startups = StartupScanner.Scan(true, true, Apps);
                try { Traces = SecurityTraces.Scan(Apps, Startups); } catch (Exception ex) { Log.Write("보안 흔적 실패: " + ex.Message); }
            }, () => ScanningStartup = false);
        }

        public void RescanRunning()
        {
            if (Demo || ScanningRunning) return;
            ScanningRunning = true; Notify();
            StartRunning();
        }

        private void StartRunning()
        {
            Run("실행 중인 프로그램", () => { Running = RunningScanner.Scan(Apps, Startups, 700); }, () => ScanningRunning = false);
        }

        public void RescanJunk()
        {
            if (Demo || ScanningJunk) return;
            ScanningJunk = true; Notify();
            StartJunk();
        }

        private void StartJunk()
        {
            Run("청소", () =>
            {
                var list = JunkCatalog.Build(Apps);
                Parallel.ForEach(list, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j => JunkCatalog.Measure(j));
                foreach (var j in list) j.Checked = j.DefaultOn && j.HasAnything && !j.Blocked;
                Junk = list;
                try { Info = SysInfo.Read(); } catch { }
            }, () => ScanningJunk = false);
        }

        /// <summary>은행·공공 보안 프로그램의 남은 흔적(인증서·폴더) — 프로그램 목록을 읽은 뒤에</summary>
        public void RescanSecurity()
        {
            if (Demo || ScanningSecurity) return;
            StartSecurity();
        }

        private void StartSecurity()
        {
            if (Demo) return;
            ScanningSecurity = true; Notify();
            Run("보안 프로그램 흔적", () => { Traces = SecurityTraces.Scan(Apps, Startups); }, () => ScanningSecurity = false);
        }

        public void RescanMenus()
        {
            if (Demo || ScanningMenus) return;
            StartMenus();
        }

        private void StartMenus()
        {
            ScanningMenus = true; Notify();
            Run("오른쪽 클릭 메뉴", () => { Menus = ContextMenus.Scan(); }, () => ScanningMenus = false);
        }

        public void RescanExtensions()
        {
            if (Demo || ScanningExtensions) return;
            StartExtensions();
        }

        private void StartExtensions()
        {
            ScanningExtensions = true; Notify();
            Run("확장 프로그램", () =>
            {
                var prof = BrowserProfiles.All();
                Profiles = prof;
                Extensions = ExtensionScanner.Scan(prof);
            }, () => ScanningExtensions = false);
        }

        public void RescanCookies()
        {
            if (Demo || ScanningCookies) return;
            ScanningCookies = true; Notify();
            Run("쿠키", () =>
            {
                var prof = BrowserProfiles.All();
                Profiles = prof;
                Cookies = CookieCleaner.Scan(prof);
            }, () => ScanningCookies = false);
        }

        public void CheckUpdates()
        {
            if (Demo || ScanningUpdates) return;
            ScanningUpdates = true; Notify();
            var cts = new CancellationTokenSource();
            UpdateCts = cts;
            Run("업데이트 확인", () => { var r = Winget.Check(Apps, cts.Token); if (!cts.IsCancellationRequested) Updates = r; }, () => ScanningUpdates = false);
        }

        public void ScanSpace(string root)
        {
            if (Demo) return;
            if (SpaceCts != null) SpaceCts.Cancel();
            var cts = new CancellationTokenSource();
            SpaceCts = cts;
            ScanningSpace = true; SpaceProgress = root; Space = null; Notify();
            Run("용량", () =>
            {
                var r = SpaceScanner.Scan(root, 100, (p, n) => { SpaceProgress = "파일 " + Fmt.Count((int)Math.Min(int.MaxValue, n)) + "개 · " + p; NotifyProgress(); }, cts.Token);
                if (!cts.IsCancellationRequested) Space = r;
            }, () => { if (SpaceCts == cts) ScanningSpace = false; });
        }

        public void ScanDups(DupFinder.Options o)
        {
            if (Demo) return;
            if (DupCts != null) DupCts.Cancel();
            var cts = new CancellationTokenSource();
            DupCts = cts;
            ScanningDups = true; DupProgress = "파일 목록 만드는 중"; Dups = null; Notify();
            Run("중복 파일", () =>
            {
                var r = DupFinder.Find(o, p => { DupProgress = p; NotifyProgress(); }, cts.Token);
                if (!cts.IsCancellationRequested) Dups = r;
            }, () => { if (DupCts == cts) ScanningDups = false; });
        }

        public List<Finding> Findings()
        {
            if (Info == null) return new List<Finding>();
            var f = Diagnose.Run(Info, JunkAll, Startups, Apps, Running);
            var ext = Extensions;
            if (ext != null)
            {
                int ad = ext.Count(e => e.Level == 0);
                if (ad > 0)
                {
                    var names = string.Join(", ", ext.Where(e => e.Level == 0).Select(e => e.Name).Take(3));
                    f.Add(new Finding { Level = Level.Warn, Title = "광고형일 수 있는 브라우저 확장이 " + ad + "개 있어요", Detail = names + ". 검색 엔진·새 탭을 바꾸거나 공식 스토어가 아닌 곳에서 설치된 확장이에요.", Action = "browser-ext", ActionText = "확장 프로그램 보기" });
                    f = f.OrderBy(x => x.Level).ToList();
                }
            }
            return f;
        }
    }
}
