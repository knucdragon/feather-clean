using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading;

namespace FeatherClean.Core
{
    public sealed class RunningProc
    {
        public int Pid;
        public string Name = "";
        public string Path = "";
        public long Memory;
        public double Cpu;      // 0~1 (전체 CPU 대비)
        public bool HasWindow;
        public string Service;  // 서비스로 도는 경우 서비스 이름
    }

    /// <summary>지금 떠 있는 프로그램 묶음 (소속 프로그램 하나에 프로세스 여러 개)</summary>
    public sealed class RunningGroup
    {
        public string Name = "";
        public string Publisher = "";
        public string Folder = "";
        public InstalledApp Owner;            // 지울 수 있는 설치 프로그램
        public List<RunningProc> Procs = new List<RunningProc>();
        public List<StartupItem> AutoStarts = new List<StartupItem>(); // 이 묶음을 자동으로 켜는 등록
        public long Memory { get { return Procs.Sum(p => p.Memory); } }
        public double Cpu { get { return Procs.Sum(p => p.Cpu); } }
        public bool Background { get { return Procs.All(p => !p.HasWindow); } }

        public int Priority;      // 삭제 순위 (소속 프로그램 기준)
        public string Role = "";
        public string Impact = "";
        public string Tag;

        /// <summary>어떻게 켜졌는지 (서비스·시작프로그램·예약 작업·직접 실행)</summary>
        public string HowStarted
        {
            get
            {
                var parts = new List<string>();
                if (Procs.Any(p => p.Service != null)) parts.Add("서비스");
                foreach (var a in AutoStarts.Where(x => x.Enabled && x.Kind != StartupKind.Service).Select(x => x.KindLabel).Distinct()) parts.Add(a);
                if (parts.Count == 0) parts.Add(Background ? "다른 프로그램이 실행" : "직접 실행");
                return string.Join(" · ", parts.Distinct());
            }
        }
    }

    public static class RunningScanner
    {
        // 화면에 안 보이게 할 윈도 기본·이 프로그램
        private static readonly HashSet<string> Hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "System", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "fontdrvhost", "dwm", "explorer",
            "sihost", "taskhostw", "RuntimeBroker", "ctfmon", "conhost", "dllhost", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost",
            "TextInputHost", "LockApp", "SecurityHealthSystray", "SecurityHealthService", "MsMpEng", "NisSrv", "spoolsv", "audiodg", "WmiPrvSE",
            "smartscreen", "Memory Compression", "SearchIndexer", "SgrmBroker", "WUDFHost", "dasHost", "lsaiso", "MpDefenderCoreService", "FeatherClean",
        };

        /// <summary>떠 있는 프로세스를 소속 프로그램별로 묶음. CPU는 sampleMs 동안 잰 사용률</summary>
        public static List<RunningGroup> Scan(IList<InstalledApp> apps, IList<StartupItem> startups, int sampleMs)
        {
            var procs = new List<RunningProc>();
            if (!Env.IsWindows) return new List<RunningGroup>();
            var winDir = AppPaths.Windows;
            var svcByPid = ServicePids();
            var first = new Dictionary<int, long>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (Hidden.Contains(p.ProcessName) || p.Id == 0 || p.Id == 4) continue;
                    var path = Native.ProcessPath(p.Id);
                    if (string.IsNullOrEmpty(path)) continue; // 보호된 시스템 프로세스
                    if (AppPaths.IsUnder(path, winDir) && FileMeta.IsMicrosoft(path)) continue;
                    var rp = new RunningProc { Pid = p.Id, Name = p.ProcessName, Path = path };
                    try { rp.Memory = p.PrivateMemorySize64 > 0 ? p.PrivateMemorySize64 : p.WorkingSet64; } catch { }
                    try { rp.HasWindow = p.MainWindowHandle != IntPtr.Zero; } catch { }
                    string svc;
                    if (svcByPid.TryGetValue(p.Id, out svc)) rp.Service = svc;
                    procs.Add(rp);
                    first[p.Id] = Native.ProcessCpu(p.Id);
                }
                catch { }
                finally { p.Dispose(); }
            }
            // CPU 사용률: 잠깐 기다렸다가 다시 잼
            if (sampleMs > 0)
            {
                var sw = Stopwatch.StartNew();
                Thread.Sleep(sampleMs);
                double wall = sw.Elapsed.TotalMilliseconds * 10000.0 * Environment.ProcessorCount;
                foreach (var rp in procs)
                {
                    long a = first[rp.Pid], b = Native.ProcessCpu(rp.Pid);
                    if (a >= 0 && b >= a && wall > 0) rp.Cpu = (b - a) / wall;
                }
            }
            return Group(procs, apps, startups);
        }

        public static List<RunningGroup> Group(List<RunningProc> procs, IList<InstalledApp> apps, IList<StartupItem> startups)
        {
            var groups = new Dictionary<string, RunningGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var rp in procs)
            {
                InstalledApp owner = null;
                if (apps != null)
                    foreach (var a in apps)
                    {
                        if (string.IsNullOrEmpty(a.InstallLocation) || a.InstallLocation.Length < 6) continue;
                        if (AppPaths.IsUnder(rp.Path, a.InstallLocation) && (owner == null || a.InstallLocation.Length > owner.InstallLocation.Length)) owner = a;
                    }
                var company = FileMeta.Company(rp.Path);
                string key, name;
                if (owner != null) { key = "app|" + owner.Id; name = owner.Name; }
                else if (company.Length > 0 && !company.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)) { key = "co|" + company; name = StartupScanner.CleanCompany(company); }
                else
                {
                    var desc = FileMeta.Description(rp.Path);
                    key = "exe|" + rp.Path;
                    name = desc.Length > 0 ? desc : rp.Name;
                }
                RunningGroup g;
                if (!groups.TryGetValue(key, out g))
                {
                    g = new RunningGroup { Name = name, Owner = owner, Publisher = owner != null ? owner.Publisher : company, Folder = Path.GetDirectoryName(rp.Path) };
                    groups[key] = g;
                }
                g.Procs.Add(rp);
            }
            foreach (var g in groups.Values)
            {
                if (startups != null)
                    foreach (var s in startups)
                    {
                        if (string.IsNullOrEmpty(s.ExePath)) continue;
                        bool hit = g.Procs.Any(p => string.Equals(p.Path, s.ExePath, StringComparison.OrdinalIgnoreCase))
                                   || (g.Owner != null && !string.IsNullOrEmpty(g.Owner.InstallLocation) && AppPaths.IsUnder(s.ExePath, g.Owner.InstallLocation))
                                   || g.Procs.Any(p => p.Service != null && s.Kind == StartupKind.Service && string.Equals(s.ValueName, p.Service, StringComparison.OrdinalIgnoreCase));
                        if (hit) g.AutoStarts.Add(s);
                    }
                Classify(g);
            }
            return groups.Values.OrderByDescending(x => x.Memory).ToList();
        }

        public static void Classify(RunningGroup g)
        {
            if (g.Owner != null && (g.Owner.Priority != 0 || !string.IsNullOrEmpty(g.Owner.Role)))
            {
                g.Priority = g.Owner.Priority; g.Role = g.Owner.Role; g.Impact = g.Owner.Impact; g.Tag = g.Owner.Tag;
            }
            var names = string.Join(" ", g.Procs.Select(p => p.Name + " " + (p.Service ?? "")));
            // PC를 켤 때 자동으로 뜨는 묶음은 '지우면'보다 '끄면' 어떻게 되는지가 더 중요함 — 시작프로그램 규칙에 있으면 그 설명을 씀
            var off = Kb.Match(Kb.Startup, g.Name, g.Publisher, names);
            if (!off.Matched) off = Kb.Match(Kb.Services, g.Name, g.Publisher, names);
            if (string.IsNullOrEmpty(g.Role))
            {
                var r = Kb.Match(Kb.Apps, g.Name, g.Publisher, names);
                if (!r.Matched) r = Kb.Match(Kb.Startup, g.Name, g.Publisher, names);
                if (!r.Matched) r = Kb.Match(Kb.Services, g.Name, g.Publisher, names);
                if (r.Matched) { g.Priority = r.Priority; g.Role = r.Role; g.Impact = r.Impact; g.Tag = r.Tag; }
            }
            if (off.Matched && g.AutoStarts.Count > 0 && !string.IsNullOrEmpty(g.Role)) g.Impact = off.Impact;
            if (string.IsNullOrEmpty(g.Role))
            {
                var desc = g.Procs.Select(p => FileMeta.Description(p.Path)).FirstOrDefault(d => d.Length > 0);
                if (desc != null) g.Role = "파일 설명에 '" + desc + "'라고 적혀 있어요." + (g.Publisher.Length > 0 ? " 만든 곳은 '" + g.Publisher + "'라고 나와요." : "");
                else g.Role = g.Publisher.Length > 0 ? "'" + g.Publisher + "'에서 만든 프로그램이에요." : "어떤 프로그램인지 알려진 정보가 없어요.";
                g.Impact = g.Owner != null ? "쓰지 않는다면 끄거나 지워도 돼요. 무엇인지 모르겠으면 '웹 검색'으로 먼저 확인해 보세요."
                                           : "설치 목록에 없는 프로그램이에요. '위치 열기'로 어디에 있는지 먼저 확인해 보세요.";
            }
        }

        /// <summary>서비스로 도는 프로세스 번호 → 서비스 이름 (WMI 없이 서비스 관리자에서 바로 읽음)</summary>
        private static Dictionary<int, string> ServicePids()
        {
            var map = new Dictionary<int, string>();
            try
            {
                foreach (var sc in ServiceController.GetServices())
                {
                    try
                    {
                        if (sc.Status != ServiceControllerStatus.Running) continue;
                        int pid = ServicePid(sc.ServiceName);
                        if (pid > 0 && !map.ContainsKey(pid)) map[pid] = sc.ServiceName;
                    }
                    catch { }
                    finally { sc.Dispose(); }
                }
            }
            catch { }
            return map;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct SERVICE_STATUS_PROCESS
        {
            public int dwServiceType, dwCurrentState, dwControlsAccepted, dwWin32ExitCode, dwServiceSpecificExitCode, dwCheckPoint, dwWaitHint, dwProcessId, dwServiceFlags;
        }

        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool QueryServiceStatusEx(IntPtr svc, int level, ref SERVICE_STATUS_PROCESS buf, int size, out int needed);

        private static IntPtr _scm = IntPtr.Zero;

        private static int ServicePid(string name)
        {
            if (_scm == IntPtr.Zero) _scm = Native.OpenSCManager(null, null, Native.SC_MANAGER_CONNECT);
            if (_scm == IntPtr.Zero) return 0;
            var h = Native.OpenService(_scm, name, 0x0004); // SERVICE_QUERY_STATUS
            if (h == IntPtr.Zero) return 0;
            try
            {
                var st = new SERVICE_STATUS_PROCESS();
                int need;
                return QueryServiceStatusEx(h, 0, ref st, System.Runtime.InteropServices.Marshal.SizeOf(st), out need) ? st.dwProcessId : 0;
            }
            finally { Native.CloseServiceHandle(h); }
        }

        /// <summary>지금 끄기 — 서비스는 멈추고(관리자 필요), 나머지는 프로세스 종료. 실패한 이유 목록을 돌려줌</summary>
        public static List<string> Stop(RunningGroup g)
        {
            var errs = new List<string>();
            foreach (var svc in g.Procs.Where(p => p.Service != null).Select(p => p.Service).Distinct())
            {
                try
                {
                    using (var sc = new ServiceController(svc))
                    {
                        if (sc.CanStop) { sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15)); }
                        else errs.Add(svc + ": 멈출 수 없는 서비스");
                    }
                }
                catch (InvalidOperationException) { errs.Add(svc + ": 관리자 권한이 필요해요"); }
                catch (Exception ex) { errs.Add(svc + ": " + ex.Message); }
            }
            foreach (var p in g.Procs.Where(p => p.Service == null))
            {
                try
                {
                    using (var proc = Process.GetProcessById(p.Pid))
                    {
                        if (proc.HasExited) continue;
                        if (p.HasWindow) { proc.CloseMainWindow(); if (proc.WaitForExit(3000)) continue; }
                        proc.Kill();
                        proc.WaitForExit(3000);
                    }
                }
                catch (ArgumentException) { } // 이미 꺼짐
                catch (System.ComponentModel.Win32Exception) { errs.Add(p.Name + ": 관리자 권한이 필요해요"); }
                catch (Exception ex) { errs.Add(p.Name + ": " + ex.Message); }
            }
            return errs;
        }
    }
}
