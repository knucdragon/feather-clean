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

        public bool ScanningApps, ScanningStartup, ScanningRunning, ScanningJunk, ScanningSpace, ScanningDups;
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

        private void Run(string what, Action work)
        {
            Task.Run(() =>
            {
                var sw = Stopwatch.StartNew();
                try { work(); }
                catch (Exception ex) { Log.Write(what + " 검사 실패: " + ex); }
                Log.Write(what + " 검사 " + sw.ElapsedMilliseconds + "ms");
                Notify();
            });
        }

        /// <summary>처음 켤 때: PC 정보 → 프로그램 → 켜질 때 → 떠 있는 것 → 청소 순서로 (화면은 차례로 채워짐)</summary>
        public void ScanAll()
        {
            if (Demo) return;
            ScanningApps = ScanningStartup = ScanningRunning = ScanningJunk = true;
            Notify();
            Task.Run(() =>
            {
                try { Info = SysInfo.Read(); } catch (Exception ex) { Log.Write("PC 정보 실패: " + ex.Message); }
                Notify();
                try { Apps = AppScanner.Scan(); } catch (Exception ex) { Log.Write("프로그램 검사 실패: " + ex); Apps = new List<InstalledApp>(); }
                ScanningApps = false; Notify();
                try { Startups = StartupScanner.Scan(true, true, Apps); } catch (Exception ex) { Log.Write("켜질 때 검사 실패: " + ex); Startups = new List<StartupItem>(); }
                ScanningStartup = false; Notify();
                RescanJunk();
                RescanRunning();
            });
        }

        public void RescanApps()
        {
            if (Demo) return;
            ScanningApps = true; Notify();
            Run("프로그램", () =>
            {
                Apps = AppScanner.Scan();
                ScanningApps = false;
                if (Startups != null) foreach (var s in Startups) StartupScanner.Classify(s, Apps);
            });
        }

        public void RescanStartup()
        {
            if (Demo) return;
            ScanningStartup = true; Notify();
            Run("켜질 때", () => { Startups = StartupScanner.Scan(true, true, Apps); ScanningStartup = false; });
        }

        public void RescanRunning()
        {
            if (Demo) return;
            ScanningRunning = true; Notify();
            Run("떠 있는 프로그램", () => { Running = RunningScanner.Scan(Apps, Startups, 700); ScanningRunning = false; });
        }

        public void RescanJunk()
        {
            if (Demo) return;
            ScanningJunk = true; Notify();
            Run("청소", () =>
            {
                var list = JunkCatalog.Build(Apps);
                Parallel.ForEach(list, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j => JunkCatalog.Measure(j));
                foreach (var j in list) if (j.Blocked || !j.HasAnything) j.Checked = false;
                Junk = list;
                ScanningJunk = false;
                try { Info = SysInfo.Read(); } catch { }
            });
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
                ScanningSpace = false;
            });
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
                ScanningDups = false;
            });
        }

        public List<Finding> Findings()
        {
            if (Info == null) return new List<Finding>();
            return Diagnose.Run(Info, JunkAll, Startups, Apps, Running);
        }
    }
}
