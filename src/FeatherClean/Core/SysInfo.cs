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
                        s.Os = name.Replace("Windows", "윈도").Replace("Home", "Home").Trim();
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
                var detail = sd.Letter + " 여유 " + Fmt.Size(sd.Free) + " (" + Fmt.Percent(free) + ")";
                if (free < 0.10) f.Add(new Finding { Level = Level.Danger, Title = "시스템 드라이브 공간이 거의 없음", Detail = detail + " — 10% 아래면 윈도 업데이트·임시 파일 때문에 느려짐", Action = "space", ActionText = "용량 보기" });
                else if (free < 0.15) f.Add(new Finding { Level = Level.Warn, Title = "시스템 드라이브 여유가 적음", Detail = detail + " — 15~20% 이상을 권장", Action = "space", ActionText = "용량 보기" });
                else f.Add(new Finding { Level = Level.Good, Title = "시스템 드라이브 여유 충분", Detail = detail });
            }
            if (s.RamTotal > 0)
            {
                var top = running == null ? null : running.OrderByDescending(r => r.Memory).FirstOrDefault();
                var topText = top == null ? "" : " · 가장 많이 쓰는 것: " + top.Name + " " + Fmt.Size(top.Memory);
                if (s.RamLoad >= 85) f.Add(new Finding { Level = Level.Warn, Title = "메모리를 많이 쓰는 중", Detail = "사용률 " + s.RamLoad + "% (" + Fmt.Size(s.RamTotal - s.RamFree) + " / " + Fmt.Size(s.RamTotal) + ")" + topText, Action = "running", ActionText = "떠 있는 프로그램 보기" });
                else f.Add(new Finding { Level = Level.Good, Title = "메모리 여유 있음", Detail = "사용률 " + s.RamLoad + "% · 전체 " + Fmt.Size(s.RamTotal) });
            }
            if (startups != null)
            {
                int on = startups.Count(x => x.Enabled && x.Kind != StartupKind.Service && x.Kind != StartupKind.Task);
                int rec = startups.Count(x => x.Enabled && (x.Priority == 2 || x.Priority == 1));
                if (rec > 0) f.Add(new Finding { Level = on >= 10 ? Level.Warn : Level.Info, Title = "켜질 때 같이 뜨는 프로그램 " + on + "개", Detail = "끄기 권장 " + rec + "개 — 끄면 부팅이 빨라지고 메모리가 남음 (다시 켤 수 있음)", Action = "startup", ActionText = "켜질 때 보기" });
                else f.Add(new Finding { Level = Level.Good, Title = "켜질 때 뜨는 프로그램 정리됨", Detail = "켜짐 " + on + "개" });
            }
            if (s.Uptime.TotalDays >= 7)
                f.Add(new Finding { Level = Level.Info, Title = "오래 켜 둔 상태", Detail = "마지막 재시작 " + Fmt.Duration(s.Uptime) + " 전 — 다시 시작하면 메모리·임시 파일이 정리됨" });
            if (s.RebootPending)
                f.Add(new Finding { Level = Level.Warn, Title = "업데이트 마무리를 위해 재시작이 필요함", Detail = "재시작 전까지 일부 업데이트가 반쯤 적용된 상태" });
            if (s.PowerPlan == "절전")
                f.Add(new Finding { Level = Level.Warn, Title = "전원 모드가 '절전'", Detail = "CPU 속도를 낮추는 설정 — 전원에 꽂아 쓰면 '균형 조정' 권장", Action = "power", ActionText = "전원 설정 열기" });
            if (sd != null && sd.Ssd == false)
                f.Add(new Finding { Level = Level.Info, Title = "윈도가 하드디스크(HDD)에 설치됨", Detail = "체감 속도는 SSD로 바꾸는 효과가 가장 큼" });
            if (junk > 512L * 1024 * 1024)
                f.Add(new Finding { Level = junk > 5L * 1024 * 1024 * 1024 ? Level.Warn : Level.Info, Title = "정리하면 " + Fmt.Size(junk) + " 확보", Detail = "임시 파일·캐시·설치 잔재", Action = "clean", ActionText = "청소 보기" });
            if (apps != null)
            {
                int del = apps.Count(a => a.Priority == 1 || a.Priority == 2);
                int sec = apps.Count(a => a.IsSecurityModule);
                if (del > 0) f.Add(new Finding { Level = Level.Info, Title = "지워도 되는 프로그램 " + del + "개", Detail = sec > 0 ? "금융·공공 보안 모듈 " + sec + "개 포함" : "광고형·상주 프로그램 등", Action = "apps", ActionText = "프로그램 보기" });
            }
            return f.OrderBy(x => x.Level).ToList();
        }
    }
}
