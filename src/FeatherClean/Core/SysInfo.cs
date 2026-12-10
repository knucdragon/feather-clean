using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace FeatherClean.Core
{
    public sealed class DriveStat
    {
        public string Letter;
        public string Label;
        public long Total;
        public long Free;
        public bool? Ssd;
        public bool IsSystem;
        public double UsedRatio { get { return Total <= 0 ? 0 : 1 - (double)Free / Total; } }
        public double FreeRatio { get { return Total <= 0 ? 0 : (double)Free / Total; } }
        public string Kind { get { return Ssd == true ? "SSD" : (Ssd == false ? "HDD" : ""); } }
    }

    public sealed class SysInfo
    {
        public string Os = "";
        public string Edition = "";     // Core = Home, Professional …
        public string OsVersion = "";
        public int Build;
        public string Cpu = "";
        public int Cores;
        public long RamTotal;
        public long RamFree;
        public int RamLoad;             // %
        public string Gpu = "";
        public TimeSpan Uptime;
        public string PowerPlan = "";
        public string PowerPlanId = "";
        public bool RebootPending;
        public string Board = "";
        public List<DriveStat> Drives = new List<DriveStat>();

        public bool IsHome { get { return Edition.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0 || Edition.IndexOf("Home", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public DriveStat SystemDrive { get { return Drives.FirstOrDefault(d => d.IsSystem) ?? Drives.FirstOrDefault(); } }

        public static SysInfo Read()
        {
            var s = new SysInfo();
            if (!Env.IsWindows) return s;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k != null)
                    {
                        var name = Convert.ToString(k.GetValue("ProductName") ?? "");
                        int build;
                        int.TryParse(Convert.ToString(k.GetValue("CurrentBuildNumber") ?? "0"), out build);
                        s.Build = build;
                        if (build >= 22000) name = name.Replace("Windows 10", "Windows 11"); // 윈도 11도 이름이 10으로 남아 있음
                        s.Os = name.Replace("Windows", "윈도우").Replace("Home", "Home").Trim();
                        s.Edition = Convert.ToString(k.GetValue("EditionID") ?? "");
                        s.OsVersion = Convert.ToString(k.GetValue("DisplayVersion") ?? k.GetValue("ReleaseId") ?? "");
                    }
                }
            }
            catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    if (k != null) s.Cpu = Convert.ToString(k.GetValue("ProcessorNameString") ?? "").Trim();
            }
            catch { }
            s.Cores = Environment.ProcessorCount;
            try
            {
                var m = new Native.MEMORYSTATUSEX();
                if (Native.GlobalMemoryStatusEx(m)) { s.RamTotal = (long)m.ullTotalPhys; s.RamFree = (long)m.ullAvailPhys; s.RamLoad = (int)m.dwMemoryLoad; }
            }
            catch { }
            try { s.Uptime = TimeSpan.FromMilliseconds(Native.GetTickCount64()); } catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (k != null)
                    {
                        var names = new List<string>();
                        foreach (var sub in k.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
                        {
                            try
                            {
                                using (var a = k.OpenSubKey(sub))
                                {
                                    var d = a == null ? null : a.GetValue("DriverDesc") as string;
                                    if (!string.IsNullOrEmpty(d) && d.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) < 0 && d.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) < 0 && !names.Contains(d)) names.Add(d);
                                }
                            }
                            catch { }
                        }
                        s.Gpu = string.Join(" · ", names);
                    }
                }
            }
            catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
                    if (k != null) s.Board = (Convert.ToString(k.GetValue("BaseBoardManufacturer") ?? "") + " " + Convert.ToString(k.GetValue("BaseBoardProduct") ?? "")).Trim();
            }
            catch { }
            ReadPower(s);
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
                    s.RebootPending = k != null;
                if (!s.RebootPending)
                    using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending"))
                        s.RebootPending = k != null;
            }
            catch { }
            var sysRoot = AppPaths.SystemRoot;
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    s.Drives.Add(new DriveStat
                    {
                        Letter = d.Name.TrimEnd('\\'),
                        Label = d.VolumeLabel,
                        Total = d.TotalSize,
                        Free = d.AvailableFreeSpace,
                        Ssd = Native.IsSsd(d.Name.Substring(0, 1)),
                        IsSystem = string.Equals(d.Name, sysRoot, StringComparison.OrdinalIgnoreCase),
                    });
                }
                catch { }
            }
            return s;
        }

        private static void ReadPower(SysInfo s)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes"))
                {
                    var id = k == null ? null : Convert.ToString(k.GetValue("ActivePowerScheme") ?? "");
                    if (string.IsNullOrEmpty(id)) return;
                    s.PowerPlanId = id.ToLowerInvariant();
                    switch (s.PowerPlanId)
                    {
                        case "381b4222-f694-41f0-9685-ff5bb260df2e": s.PowerPlan = "균형 조정"; break;
                        case "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c": s.PowerPlan = "고성능"; break;
                        case "a1841308-3541-4fab-bc81-f71556f20b4a": s.PowerPlan = "절전"; break;
                        case "e9a42b02-d5df-448d-aa00-03f14749eb61": s.PowerPlan = "최고의 성능"; break;
                        default:
                            using (var p = k.OpenSubKey(id))
                            {
                                var fn = p == null ? null : Convert.ToString(p.GetValue("FriendlyName") ?? "");
                                if (!string.IsNullOrEmpty(fn) && fn.Contains(",")) fn = fn.Substring(fn.LastIndexOf(',') + 1);
                                s.PowerPlan = string.IsNullOrEmpty(fn) || fn.StartsWith("@") ? "사용자 지정" : fn;
                            }
                            break;
                    }
                }
            }
            catch { }
        }
    }

    public enum Level { Danger, Warn, Good, Info }

    public sealed class Finding
    {
        public Level Level;
        public string Title;
        public string Detail;
        public string Action;   // 눌렀을 때 갈 화면 ("clean", "apps", "startup", "running", "space") 또는 null
        public string ActionText;
    }

    /// <summary>'왜 느린지' — 숫자를 근거로 한 줄씩 (겁주는 점수 없음)</summary>
    public static class Diagnose
    {
        public static List<Finding> Run(SysInfo s, long junk, IList<StartupItem> startups, IList<InstalledApp> apps, IList<RunningGroup> running)
        {
            var f = new List<Finding>();
            var sd = s.SystemDrive;
            if (sd != null && sd.Total > 0)
            {
                double free = sd.FreeRatio;
                var detail = sd.Letter.TrimEnd(':') + " 드라이브에 " + Fmt.Size(sd.Free) + "(" + Fmt.Percent(free) + ")가 남아 있어요";
                if (free < 0.10) f.Add(new Finding { Level = Level.Danger, Title = "시스템 드라이브 공간이 거의 없어요", Detail = detail + ". 10%보다 적으면 윈도우 업데이트와 임시 파일이 쌓일 자리가 없어서 PC가 느려져요", Action = "space", ActionText = "큰 파일 찾기" });
                else if (free < 0.15) f.Add(new Finding { Level = Level.Warn, Title = "시스템 드라이브 여유가 적어요", Detail = detail + ". 15~20% 넘게 비워 두면 PC가 쾌적해요", Action = "space", ActionText = "큰 파일 찾기" });
                else f.Add(new Finding { Level = Level.Good, Title = "시스템 드라이브 여유가 충분해요", Detail = detail });
            }
            if (s.RamTotal > 0)
            {
                var top = running == null ? null : running.OrderByDescending(r => r.Memory).FirstOrDefault();
                var topText = top == null ? "" : ". 가장 많이 쓰는 프로그램은 " + top.Name + "(" + Fmt.Size(top.Memory) + ")";
                if (s.RamLoad >= 85) f.Add(new Finding { Level = Level.Warn, Title = "메모리를 많이 쓰고 있어요", Detail = "전체 " + Fmt.Size(s.RamTotal) + " 가운데 " + s.RamLoad + "%를 쓰는 중" + topText + ". 실행 중인 프로그램을 종료하면 PC가 가벼워져요", Action = "running", ActionText = "실행 중인 프로그램 보기" });
                else f.Add(new Finding { Level = Level.Good, Title = "메모리 여유가 있어요", Detail = "전체 " + Fmt.Size(s.RamTotal) + " 가운데 " + s.RamLoad + "%를 쓰는 중" });
            }
            if (startups != null)
            {
                int on = startups.Count(x => x.Enabled && x.Kind != StartupKind.Service && x.Kind != StartupKind.Task);
                int rec = startups.Count(x => x.Enabled && x.Priority == 2);
                if (rec > 0 && on >= 8) f.Add(new Finding { Level = Level.Warn, Title = "부팅할 때 자동으로 실행되는 프로그램이 많아요", Detail = "지금 " + on + "개가 자동으로 실행돼요. 그중 " + rec + "개는 꺼도 괜찮아요. 끄면 부팅이 빨라지고 메모리 여유가 생겨요", Action = "startup", ActionText = "시작프로그램 보기" });
                else if (rec == 0) f.Add(new Finding { Level = Level.Good, Title = "시작프로그램이 잘 정리돼 있어요", Detail = "자동으로 실행되는 것은 " + on + "개예요" });
            }
            if (apps != null)
            {
                var sec = apps.Where(a => a.IsSecurityModule && !SecurityKeep.Has(a.Name)).ToList();
                int resident = running == null ? 0 : running.Count(g => g.Owner != null && g.Owner.IsSecurityModule && !SecurityKeep.Has(g.Owner.Name));
                if (sec.Count >= 3)
                    f.Add(new Finding { Level = Level.Warn, Title = "은행·공공 보안 프로그램이 " + sec.Count + "개 설치돼 있어요", Detail = (resident > 0 ? "그중 " + resident + "개는 지금도 백그라운드에 상주하고 있어요. " : "") + "한 번에 지워도 필요할 때 그 사이트가 다시 설치하라고 알려 줘요", Action = "security", ActionText = "보안 프로그램 정리" });
            }
            if (s.Uptime.TotalDays >= 7)
                f.Add(new Finding { Level = Level.Info, Title = "PC를 오래 켜 두었어요", Detail = "마지막으로 다시 시작한 지 " + Fmt.Duration(s.Uptime) + " 지났어요. 다시 시작하면 메모리와 임시 파일이 정리돼요" });
            if (s.RebootPending)
                f.Add(new Finding { Level = Level.Warn, Title = "업데이트를 마치려면 다시 시작해야 해요", Detail = "다시 시작하기 전까지는 일부 업데이트가 반만 적용돼 있어요" });
            if (s.PowerPlan == "절전")
                f.Add(new Finding { Level = Level.Warn, Title = "전원 모드가 '절전'으로 되어 있어요", Detail = "절전 모드는 CPU 속도를 낮춰요. 전원을 꽂아 쓸 때는 '균형 조정'이 좋아요", Action = "power", ActionText = "전원 설정 열기" });
            if (sd != null && sd.Ssd == false)
                f.Add(new Finding { Level = Level.Info, Title = "윈도우가 하드디스크(HDD)에 설치돼 있어요", Detail = "SSD로 바꾸면 체감 속도가 가장 크게 좋아져요" });
            foreach (var x in f) if (!string.IsNullOrEmpty(x.Detail) && !x.Detail.EndsWith(".")) x.Detail += ".";
            return f.OrderBy(x => x.Level).ToList();
        }
    }
}
