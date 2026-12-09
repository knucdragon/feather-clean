using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using Microsoft.Win32;

namespace FeatherClean.Core
{
    public enum StartupKind { Run, Folder, StoreApp, Task, Service }

    public sealed class StartupItem
    {
        public StartupKind Kind;
        public string Key;            // 고유 이름 (기록·되돌리기용)
        public string Name = "";      // 설정 앱에 보이는 이름
        public string ValueName = ""; // 레지스트리 값 이름·바로 가기 파일 이름·작업 경로·서비스 이름
        public string Command = "";
        public string ExePath = "";
        public string Publisher = "";
        public string Location = "";  // 사람이 읽는 위치
        public bool Machine;          // 모든 사용자용 (관리자 필요)
        public bool Wow64;            // 32비트 등록 위치
        public bool Enabled;
        public bool Missing;          // 실행 파일이 없음 — 잔재
        public string Trigger = "";   // 예약 작업: 로그인할 때 등
        public int ServiceStart;      // 서비스: 원래 시작 방식
        public bool DelayedStart;
        public bool Running;

        public int Priority;
        public string Role = "";
        public string Impact = "";
        public string Tag;
        public string Owner = "";     // 묶어 보기: 소속 프로그램

        public bool NeedsAdmin { get { return Machine || Kind == StartupKind.Service; } }

        public string KindLabel
        {
            get
            {
                switch (Kind)
                {
                    case StartupKind.Run: return "시작프로그램";
                    case StartupKind.Folder: return "시작 폴더";
                    case StartupKind.StoreApp: return "스토어 앱";
                    case StartupKind.Task: return "예약 작업";
                    default: return "서비스";
                }
            }
        }
    }

    /// <summary>
    /// 켜질 때 같이 뜨는 것 — 작업 관리자·설정 앱과 같은 방식으로 읽고 끔
    /// (끄기 = StartupApproved 값을 바꾸는 방식이라 언제든 다시 켤 수 있음)
    /// </summary>
    public static class StartupScanner
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedRoot = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
        private const string StoreTasks = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

        public static List<StartupItem> Scan(bool includeServices, bool includeTasks, IList<InstalledApp> apps)
        {
            var list = new List<StartupItem>();
            if (!Env.IsWindows) return list;
            Safe(() => ReadRun(list, RegistryHive.CurrentUser, RegistryView.Default, false));
            Safe(() => ReadRun(list, RegistryHive.LocalMachine, RegistryView.Registry64, false));
            Safe(() => ReadRun(list, RegistryHive.LocalMachine, RegistryView.Registry32, true));
            Safe(() => ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.Startup), false));
            Safe(() => ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), true));
            Safe(() => ReadStoreTasks(list));
            if (includeTasks) Safe(() => list.AddRange(TaskReader.Read()));
            if (includeServices) Safe(() => ReadServices(list));
            foreach (var it in list) Classify(it, apps);
            return list;
        }

        private static void Safe(Action a)
        {
            try { a(); } catch (Exception ex) { Log.Write("시작프로그램 읽기 실패: " + ex.Message); }
        }

        public static void Classify(StartupItem it, IList<InstalledApp> apps)
        {
            var kb = it.Kind == StartupKind.Service ? Kb.Services : Kb.Startup;
            var r = Kb.Match(kb, it.Name, it.Publisher, it.ValueName + " " + it.ExePath);
            it.Priority = r.Priority;
            it.Role = r.Role;
            it.Impact = r.Impact;
            it.Tag = r.Tag;
            if (it.Missing && it.Kind != StartupKind.Service && it.Kind != StartupKind.StoreApp)
            {
                it.Priority = 1;
                it.Role = "프로그램은 이미 지워졌는데 시작프로그램 목록에 항목만 남아 있어요.";
                it.Impact = "지워도 PC에 영향을 주지 않아요.";
            }
            else if (!r.Matched && it.Kind != StartupKind.Service)
            {
                it.Role = string.IsNullOrEmpty(it.Publisher) ? "" : "'" + it.Publisher + "'에서 만든 프로그램이에요.";
                it.Impact = "꺼도 프로그램은 그대로 있어요. 필요할 때 직접 켜면 돼요.";
            }
            it.Owner = OwnerOf(it.ExePath, it.Publisher, it.Name, apps);
        }

        /// <summary>실행 파일이 어느 설치 프로그램 폴더 안에 있는지로 소속을 정함 (없으면 회사 이름)</summary>
        public static string OwnerOf(string exe, string publisher, string fallback, IList<InstalledApp> apps)
        {
            if (!string.IsNullOrEmpty(exe) && apps != null)
            {
                InstalledApp best = null;
                foreach (var a in apps)
                {
                    if (string.IsNullOrEmpty(a.InstallLocation) || a.InstallLocation.Length < 6) continue;
                    if (AppPaths.IsUnder(exe, a.InstallLocation) && (best == null || a.InstallLocation.Length > best.InstallLocation.Length)) best = a;
                }
                if (best != null) return best.Name;
            }
            if (!string.IsNullOrEmpty(publisher)) return CleanCompany(publisher);
            return fallback ?? "";
        }

        public static string CleanCompany(string c)
        {
            if (string.IsNullOrEmpty(c)) return "";
            var s = System.Text.RegularExpressions.Regex.Replace(c, @"[,\.]?\s*(Inc|Ltd|LLC|Co|Corp|Corporation|Limited|GmbH|S\.A|AG)\.?\s*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
            s = s.Replace("(주)", "").Replace("㈜", "").Replace("주식회사", "").Trim();
            return s.Length == 0 ? c : s;
        }

        // ───── Run 키 ─────
        private static void ReadRun(List<StartupItem> list, RegistryHive hive, RegistryView view, bool wow)
        {
            using (var b = RegistryKey.OpenBaseKey(hive, view))
            using (var k = b.OpenSubKey(RunKey))
            {
                if (k == null) return;
                var approved = hive == RegistryHive.CurrentUser ? "Run" : (wow ? "Run32" : "Run");
                foreach (var v in k.GetValueNames())
                {
                    if (string.IsNullOrEmpty(v)) continue;
                    var cmd = Convert.ToString(k.GetValue(v) ?? "");
                    var exe = CmdLine.ExeOf(cmd);
                    var machine = hive == RegistryHive.LocalMachine;
                    var it = new StartupItem
                    {
                        Kind = StartupKind.Run,
                        ValueName = v,
                        Command = cmd,
                        ExePath = exe,
                        Machine = machine,
                        Wow64 = wow,
                        Location = (machine ? "HKLM" : "HKCU") + (wow ? "\\WOW6432Node" : "") + "\\...\\Run",
                        Key = "run|" + (machine ? "m" : "u") + (wow ? "32" : "") + "|" + v,
                    };
                    it.Publisher = FileMeta.Company(exe);
                    var desc = FileMeta.Description(exe);
                    it.Name = string.IsNullOrEmpty(desc) ? v : desc;
                    it.Missing = !string.IsNullOrEmpty(exe) && Path.IsPathRooted(exe) && !File.Exists(exe);
                    it.Enabled = IsApproved(machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, approved, v);
                    list.Add(it);
                }
            }
        }

        // ───── 시작 폴더 ─────
        private static void ReadFolder(List<StartupItem> list, string dir, bool common)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir))
            {
                var name = Path.GetFileName(f);
                if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                var target = f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ShortcutTarget(f) : f;
                var it = new StartupItem
                {
                    Kind = StartupKind.Folder,
                    ValueName = name,
                    Command = target ?? f,
                    ExePath = target ?? f,
                    Machine = common,
                    Location = f,
                    Key = "folder|" + (common ? "m" : "u") + "|" + name,
                };
                it.Name = Path.GetFileNameWithoutExtension(name);
                it.Publisher = FileMeta.Company(it.ExePath);
                it.Missing = !string.IsNullOrEmpty(target) && Path.IsPathRooted(target) && !File.Exists(target) && !Directory.Exists(target);
                it.Enabled = IsApproved(common ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, "StartupFolder", name);
                list.Add(it);
            }
        }

        /// <summary>바로 가기(.lnk)가 가리키는 파일 (WScript.Shell — 명령 실행 없이 COM으로 읽음)</summary>
        public static string ShortcutTarget(string lnk)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return null;
                dynamic sh = Activator.CreateInstance(t);
                try
                {
                    dynamic sc = sh.CreateShortcut(lnk);
                    string p = sc.TargetPath;
                    return string.IsNullOrEmpty(p) ? null : p;
                }
                finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(sh); }
            }
            catch { return null; }
        }

        // ───── 스토어 앱 시작 작업 (설정 앱 > 시작 프로그램에 보이는 것) ─────
        private static void ReadStoreTasks(List<StartupItem> list)
        {
            using (var root = Registry.CurrentUser.OpenSubKey(StoreTasks))
            {
                if (root == null) return;
                foreach (var fam in root.GetSubKeyNames())
                {
                    using (var fk = root.OpenSubKey(fam))
                    {
                        if (fk == null) continue;
                        foreach (var task in fk.GetSubKeyNames())
                        {
                            using (var tk = fk.OpenSubKey(task))
                            {
                                if (tk == null) continue;
                                var st = tk.GetValue("State");
                                if (!(st is int)) continue;
                                int state = (int)st;
                                string disp;
                                lock (StoreApps.FamilyToName)
                                    if (!StoreApps.FamilyToName.TryGetValue(fam, out disp)) disp = StoreApps.Friendly(fam.Split('_')[0]);
                                list.Add(new StartupItem
                                {
                                    Kind = StartupKind.StoreApp,
                                    Name = disp,
                                    ValueName = fam + "\\" + task,
                                    Command = fam,
                                    Location = "스토어 앱 시작 작업",
                                    Enabled = state == 2 || state == 4,
                                    Key = "store|" + fam + "\\" + task,
                                    Publisher = "",
                                });
                            }
                        }
                    }
                }
            }
        }

        // ───── 서비스 (자동 시작하는 타사 서비스) ─────
        private static void ReadServices(List<StartupItem> list)
        {
            ServiceController[] all;
            try { all = ServiceController.GetServices(); } catch { return; }
            var off = Settings.ServicesTurnedOff;
            using (var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            {
                foreach (var sc in all)
                {
                    try
                    {
                        using (var k = root == null ? null : root.OpenSubKey(sc.ServiceName))
                        {
                            if (k == null) continue;
                            var start = k.GetValue("Start");
                            int st = start is int ? (int)start : 3;
                            // 자동만 — 깃털클리너가 '수동'으로 바꿔 둔 것은 '꺼 둔 것'으로 함께 보여 줌
                            bool turnedOff = st == 3 && off.Contains(sc.ServiceName);
                            if (st != 2 && !turnedOff) continue;
                            var img = Convert.ToString(k.GetValue("ImagePath") ?? "");
                            var exe = CmdLine.ExeOf(img);
                            if (exe.StartsWith("\\SystemRoot", StringComparison.OrdinalIgnoreCase)) exe = Path.Combine(AppPaths.Windows, exe.Substring(12));
                            if (FileMeta.IsMicrosoft(exe)) continue;
                            if (exe.EndsWith("svchost.exe", StringComparison.OrdinalIgnoreCase)) continue;
                            var delayed = k.GetValue("DelayedAutostart");
                            list.Add(new StartupItem
                            {
                                Kind = StartupKind.Service,
                                Name = sc.DisplayName,
                                ValueName = sc.ServiceName,
                                Command = img,
                                ExePath = exe,
                                Publisher = FileMeta.Company(exe),
                                Location = "서비스 " + sc.ServiceName,
                                Machine = true,
                                Enabled = !turnedOff,
                                ServiceStart = turnedOff ? 2 : st,
                                DelayedStart = delayed is int && (int)delayed == 1,
                                Running = sc.Status == ServiceControllerStatus.Running,
                                Missing = !string.IsNullOrEmpty(exe) && Path.IsPathRooted(exe) && !File.Exists(exe),
                                Key = "svc|" + sc.ServiceName,
                            });
                        }
                    }
                    catch { }
                    finally { sc.Dispose(); }
                }
            }
        }

        // ───── 켜짐/꺼짐 읽기·쓰기 (작업 관리자와 같은 값) ─────
        private static bool IsApproved(RegistryHive hive, string sub, string name)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(ApprovedRoot + sub))
                {
                    var v = k == null ? null : k.GetValue(name) as byte[];
                    if (v == null || v.Length == 0) return true;
                    return (v[0] & 1) == 0; // 02·06 = 켜짐, 03·07 = 꺼짐
                }
            }
            catch { return true; }
        }

        private static void WriteApproved(RegistryHive hive, string sub, string name, bool enabled)
        {
            using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (var k = b.CreateSubKey(ApprovedRoot + sub))
            {
                var data = new byte[12];
                data[0] = (byte)(enabled ? 2 : 3);
                if (!enabled)
                {
                    var ft = BitConverter.GetBytes(DateTime.Now.ToFileTime());
                    Array.Copy(ft, 0, data, 4, 8);
                }
                k.SetValue(name, data, RegistryValueKind.Binary);
            }
        }

        /// <summary>켜기·끄기. 실패하면 이유</summary>
        public static string SetEnabled(StartupItem it, bool enabled)
        {
            try
            {
                switch (it.Kind)
                {
                    case StartupKind.Run:
                        WriteApproved(it.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, it.Machine ? (it.Wow64 ? "Run32" : "Run") : "Run", it.ValueName, enabled);
                        break;
                    case StartupKind.Folder:
                        WriteApproved(it.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, "StartupFolder", it.ValueName, enabled);
                        break;
                    case StartupKind.StoreApp:
                        using (var k = Registry.CurrentUser.OpenSubKey(StoreTasks + "\\" + it.ValueName, true))
                        {
                            if (k == null) return "항목을 찾지 못했어요.";
                            k.SetValue("State", enabled ? 2 : 1, RegistryValueKind.DWord);
                        }
                        break;
                    case StartupKind.Task:
                        var err = TaskReader.SetEnabled(it.ValueName, enabled);
                        if (err != null) return err;
                        break;
                    case StartupKind.Service:
                        var e2 = Native.SetServiceStart(it.ValueName, enabled ? (uint)(it.ServiceStart == 0 ? 2 : it.ServiceStart) : Native.SERVICE_DEMAND_START);
                        if (e2 != null) return e2;
                        Settings.MarkServiceOff(it.ValueName, !enabled);
                        break;
                }
                it.Enabled = enabled;
                return null;
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (System.Security.SecurityException) { return "관리자 권한이 필요해요"; }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>등록 자체를 지움 (잔재 정리용). 바로 가기는 휴지통으로. 서비스·스토어 앱은 지우지 않고 끄기만</summary>
        public static string Delete(StartupItem it)
        {
            try
            {
                switch (it.Kind)
                {
                    case StartupKind.Run:
                        using (var b = RegistryKey.OpenBaseKey(it.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, it.Wow64 ? RegistryView.Registry32 : (it.Machine ? RegistryView.Registry64 : RegistryView.Default)))
                        using (var k = b.OpenSubKey(RunKey, true))
                            if (k != null) k.DeleteValue(it.ValueName, false);
                        RemoveApproved(it.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, it.Machine ? (it.Wow64 ? "Run32" : "Run") : "Run", it.ValueName);
                        return null;
                    case StartupKind.Folder:
                        if (!Files.ToRecycleBin(new[] { it.Location })) return "휴지통으로 옮기지 못했어요.";
                        RemoveApproved(it.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, "StartupFolder", it.ValueName);
                        return null;
                    case StartupKind.Task:
                        return TaskReader.Delete(it.ValueName);
                    default:
                        return SetEnabled(it, false);
                }
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (System.Security.SecurityException) { return "관리자 권한이 필요해요"; }
            catch (Exception ex) { return ex.Message; }
        }

        private static void RemoveApproved(RegistryHive hive, string sub, string name)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(ApprovedRoot + sub, true))
                    if (k != null) k.DeleteValue(name, false);
            }
            catch { }
        }
    }

    /// <summary>예약 작업 — 작업 스케줄러 COM으로 직접 읽음 (schtasks 명령 실행 안 함)</summary>
    public static class TaskReader
    {
        public static List<StartupItem> Read()
        {
            var list = new List<StartupItem>();
            var t = Type.GetTypeFromProgID("Schedule.Service");
            if (t == null) return list;
            dynamic svc = Activator.CreateInstance(t);
            try
            {
                svc.Connect();
                Walk(svc.GetFolder("\\"), list, 0);
            }
            finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(svc); }
            return list;
        }

        private static void Walk(dynamic folder, List<StartupItem> list, int depth)
        {
            string path = folder.Path;
            if (path.StartsWith("\\Microsoft", StringComparison.OrdinalIgnoreCase)) return;
            dynamic tasks = folder.GetTasks(1); // 숨긴 작업 포함
            foreach (dynamic task in tasks)
            {
                try
                {
                    dynamic def = task.Definition;
                    string exe = "", cmd = "";
                    foreach (dynamic act in def.Actions)
                    {
                        if ((int)act.Type == 0) { exe = AppPaths.Expand((string)act.Path); cmd = exe + " " + (string)act.Arguments; break; }
                    }
                    if (string.IsNullOrEmpty(exe)) continue;
                    var trig = Triggers(def.Triggers);
                    var author = "";
                    try { author = (string)def.RegistrationInfo.Author ?? ""; } catch { }
                    if (FileMeta.IsMicrosoft(exe) && author.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    string full = task.Path;
                    string name = task.Name;
                    list.Add(new StartupItem
                    {
                        Kind = StartupKind.Task,
                        Name = name,
                        ValueName = full,
                        Command = cmd.Trim(),
                        ExePath = exe,
                        Publisher = FileMeta.Company(exe),
                        Location = "작업 스케줄러 " + full,
                        Enabled = (bool)task.Enabled,
                        Trigger = trig,
                        Machine = true,
                        Missing = Path.IsPathRooted(exe) && !File.Exists(exe),
                        Key = "task|" + full,
                    });
                }
                catch { }
            }
            if (depth > 6) return;
            foreach (dynamic sub in folder.GetFolders(0)) Walk(sub, list, depth + 1);
        }

        private static string Triggers(dynamic triggers)
        {
            var parts = new List<string>();
            foreach (dynamic tr in triggers)
            {
                int type = tr.Type;
                switch (type)
                {
                    case 9: parts.Add("로그인할 때"); break;
                    case 8: parts.Add("켤 때"); break;
                    case 2: parts.Add("매일"); break;
                    case 3: parts.Add("매주"); break;
                    case 4: case 5: parts.Add("매월"); break;
                    case 6: parts.Add("쉴 때"); break;
                    case 1: parts.Add("정해진 때"); break;
                    case 0: parts.Add("이벤트"); break;
                    default: parts.Add("기타"); break;
                }
            }
            return string.Join("·", parts.Distinct());
        }

        private static dynamic Find(string path, out dynamic svcOut)
        {
            var t = Type.GetTypeFromProgID("Schedule.Service");
            dynamic svc = Activator.CreateInstance(t);
            svc.Connect();
            svcOut = svc;
            int cut = path.LastIndexOf('\\');
            dynamic folder = svc.GetFolder(cut <= 0 ? "\\" : path.Substring(0, cut));
            return folder.GetTask(path.Substring(cut + 1));
        }

        public static string SetEnabled(string path, bool enabled)
        {
            dynamic svc = null;
            try
            {
                dynamic task = Find(path, out svc);
                task.Enabled = enabled;
                return null;
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (Exception ex) { return ex.HResult == unchecked((int)0x80070005) ? "관리자 권한이 필요해요" : ex.Message; }
            finally { if (svc != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(svc); }
        }

        public static string Delete(string path)
        {
            dynamic svc = null;
            try
            {
                var t = Type.GetTypeFromProgID("Schedule.Service");
                svc = Activator.CreateInstance(t);
                svc.Connect();
                int cut = path.LastIndexOf('\\');
                dynamic folder = svc.GetFolder(cut <= 0 ? "\\" : path.Substring(0, cut));
                folder.DeleteTask(path.Substring(cut + 1), 0);
                return null;
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (Exception ex) { return ex.HResult == unchecked((int)0x80070005) ? "관리자 권한이 필요해요" : ex.Message; }
            finally { if (svc != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(svc); }
        }
    }
}
