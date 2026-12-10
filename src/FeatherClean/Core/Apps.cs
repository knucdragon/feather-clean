using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace FeatherClean.Core
{
    public sealed class InstalledApp
    {
        public string Id;              // 레지스트리 위치 또는 스토어 패키지 이름 (고유)
        public string Name = "";
        public string Publisher = "";
        public string Version = "";
        public DateTime InstallDate = DateTime.MinValue;
        public long Size;              // 바이트 (모르면 0)
        public string InstallLocation = "";
        public string UninstallString = "";
        public string QuietUninstallString = "";
        public string DisplayIcon = "";
        public string MsiCode;         // {GUID}이면 MSI
        public bool IsMachine;         // 모든 사용자용(HKLM)
        public RegistryView View;
        public string RegHive;         // "HKLM" / "HKCU"
        public string RegKey;

        // 스토어 앱
        public bool IsStoreApp;
        public string PackageFullName;
        public string PackageFamilyName;

        // 판단
        public int Priority;
        public string Role = "";
        public string Impact = "";
        public string Tag;
        public bool IsOrphan;          // 제거 프로그램 파일이 없음 — 목록에만 남은 잔재

        public bool IsSecurityModule { get { return Tag == Kb.SecurityTag; } }
        public bool IsMsi { get { return !string.IsNullOrEmpty(MsiCode); } }

        public string Kind
        {
            get
            {
                if (IsStoreApp) return "스토어 앱";
                if (IsMsi) return "MSI";
                return IsMachine ? "모든 사용자" : "이 사용자";
            }
        }
    }

    /// <summary>설치된 프로그램 목록 (제어판 '프로그램 추가/제거' + 스토어 앱)</summary>
    public static class AppScanner
    {
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        private static readonly Regex Guid = new Regex(@"^\{[0-9A-Fa-f\-]{36}\}$");

        public static List<InstalledApp> Scan()
        {
            var list = new List<InstalledApp>();
            if (!Env.IsWindows) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ReadHive(RegistryHive.LocalMachine, RegistryView.Registry64, list, seen);
            ReadHive(RegistryHive.LocalMachine, RegistryView.Registry32, list, seen);
            ReadHive(RegistryHive.CurrentUser, RegistryView.Default, list, seen);
            try { list.AddRange(StoreApps.Scan()); }
            catch (Exception ex) { Log.Write("스토어 앱 목록 실패: " + ex.Message); }
            foreach (var a in list) Classify(a);
            return list;
        }

        public static void Classify(InstalledApp a)
        {
            var r = Kb.Match(Kb.Apps, a.Name, a.Publisher, a.IsStoreApp ? a.PackageFamilyName : null);
            a.Priority = r.Priority;
            a.Role = r.Role;
            a.Impact = r.Impact;
            a.Tag = r.Tag;
            if (a.IsOrphan && !r.Matched)
            {
                a.Priority = 1;
                a.Role = "프로그램은 이미 지워졌는데 설치 목록에만 이름이 남아 있어요.";
                a.Impact = "목록에서 이름만 지워요. PC에 영향을 주지 않아요.";
            }
        }

        private static void ReadHive(RegistryHive hive, RegistryView view, List<InstalledApp> list, HashSet<string> seen)
        {
            RegistryKey root = null;
            try
            {
                root = RegistryKey.OpenBaseKey(hive, view).OpenSubKey(UninstallKey);
                if (root == null) return;
                foreach (var sub in root.GetSubKeyNames())
                {
                    try
                    {
                        using (var k = root.OpenSubKey(sub))
                        {
                            if (k == null) continue;
                            var a = Read(k, sub);
                            if (a == null) continue;
                            a.IsMachine = hive == RegistryHive.LocalMachine;
                            a.View = view;
                            a.RegHive = hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU";
                            a.RegKey = UninstallKey + "\\" + sub;
                            a.Id = a.RegHive + (view == RegistryView.Registry32 ? "32" : "") + "\\" + sub;
                            // 같은 프로그램이 64/32 양쪽에 보이면 하나만
                            var dedupe = a.Name + "|" + a.Version + "|" + a.Publisher;
                            if (!seen.Add(dedupe)) continue;
                            list.Add(a);
                        }
                    }
                    catch (Exception ex) { Log.Write("프로그램 항목 읽기 실패 " + sub + ": " + ex.Message); }
                }
            }
            catch (Exception ex) { Log.Write("레지스트리 읽기 실패 " + hive + ": " + ex.Message); }
            finally { if (root != null) root.Dispose(); }
        }

        private static string S(RegistryKey k, string name)
        {
            var v = k.GetValue(name);
            return v == null ? "" : v.ToString().Trim();
        }

        private static InstalledApp Read(RegistryKey k, string sub)
        {
            var name = S(k, "DisplayName");
            if (name.Length == 0) return null;
            // 윈도 구성요소·업데이트·다른 프로그램의 일부는 숨김 (제어판과 같은 기준)
            var sc = k.GetValue("SystemComponent");
            if (sc is int && (int)sc == 1) return null;
            if (S(k, "ParentKeyName").Length > 0) return null;
            var rt = S(k, "ReleaseType");
            if (rt == "Update" || rt == "Hotfix" || rt == "Security Update") return null;
            var un = S(k, "UninstallString");
            var quiet = S(k, "QuietUninstallString");
            if (un.Length == 0 && quiet.Length == 0) return null;

            var a = new InstalledApp
            {
                Name = name,
                Publisher = S(k, "Publisher"),
                Version = S(k, "DisplayVersion"),
                InstallLocation = AppPaths.Expand(S(k, "InstallLocation")).TrimEnd('\\'),
                UninstallString = un,
                QuietUninstallString = quiet,
                DisplayIcon = S(k, "DisplayIcon"),
            };
            var wi = k.GetValue("WindowsInstaller");
            if (Guid.IsMatch(sub) && ((wi is int && (int)wi == 1) || un.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0))
                a.MsiCode = sub;
            var size = k.GetValue("EstimatedSize");
            if (size is int) a.Size = (long)(int)size * 1024;
            var d = S(k, "InstallDate");
            DateTime dt;
            if (d.Length == 8 && DateTime.TryParseExact(d, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out dt)) a.InstallDate = dt;
            else
            {
                try { a.InstallDate = LastWrite(k); } catch { }
            }
            // 제거 프로그램 파일이 사라졌으면 목록에만 남은 잔재
            if (!a.IsMsi)
            {
                var exe = CmdLine.ExeOf(un.Length > 0 ? un : quiet);
                if (exe.Length > 0 && Path.IsPathRooted(exe) && !File.Exists(exe)
                    && (a.InstallLocation.Length == 0 || !Directory.Exists(a.InstallLocation)))
                    a.IsOrphan = true;
            }
            return a;
        }

        // 설치 날짜가 없으면 레지스트리 항목이 마지막으로 바뀐 때로 대신함
        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int RegQueryInfoKey(Microsoft.Win32.SafeHandles.SafeRegistryHandle h, IntPtr cls, IntPtr clsLen, IntPtr res, IntPtr subKeys, IntPtr maxSub, IntPtr maxCls, IntPtr values, IntPtr maxName, IntPtr maxData, IntPtr sec, out long lastWrite);

        private static DateTime LastWrite(RegistryKey k)
        {
            long ft;
            if (RegQueryInfoKey(k.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out ft) == 0 && ft > 0)
                return DateTime.FromFileTime(ft);
            return DateTime.MinValue;
        }

        /// <summary>아직 설치돼 있는지 (제거 후 확인용)</summary>
        public static bool StillInstalled(InstalledApp a)
        {
            if (a.IsStoreApp) return StoreApps.IsRegistered(a.PackageFullName);
            try
            {
                var hive = a.RegHive == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                using (var k = RegistryKey.OpenBaseKey(hive, a.View).OpenSubKey(a.RegKey))
                    return k != null;
            }
            catch { return true; }
        }

        /// <summary>목록에만 남은 잔재 항목 지우기 (관리자 권한이 필요할 수 있음)</summary>
        public static string RemoveOrphanEntry(InstalledApp a)
        {
            try
            {
                var hive = a.RegHive == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                using (var u = RegistryKey.OpenBaseKey(hive, a.View).OpenSubKey(UninstallKey, true))
                {
                    if (u == null) return "목록을 열 수 없음";
                    var sub = a.RegKey.Substring(a.RegKey.LastIndexOf('\\') + 1);
                    u.DeleteSubKeyTree(sub, false);
                }
                return null;
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (System.Security.SecurityException) { return "관리자 권한이 필요해요"; }
            catch (Exception ex) { return ex.Message; }
        }
    }

    /// <summary>
    /// 스토어(Appx/MSIX) 앱 — PowerShell 없이 레지스트리와 각 앱의 AppxManifest.xml에서 직접 읽음.
    /// (지난번 숨긴 PowerShell 실행이 V3 행위 탐지에 걸렸던 문제를 피한 방식)
    /// </summary>
    public static class StoreApps
    {
        private const string RepoKey = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        public static readonly Dictionary<string, string> FamilyToName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // 지우면 안 되거나 목록에 보일 필요 없는 시스템 패키지
        private static readonly string[] SkipPrefixes =
        {
            "Microsoft.VCLibs", "Microsoft.NET", "Microsoft.UI.Xaml", "Microsoft.WindowsAppRuntime", "Microsoft.Services.Store",
            "Microsoft.DirectXRuntime", "Microsoft.Advertising", "Microsoft.Windows.", "Windows.", "Microsoft.AAD", "Microsoft.AccountsControl",
            "Microsoft.AsyncTextService", "Microsoft.BioEnrollment", "Microsoft.CredDialogHost", "Microsoft.ECApp", "Microsoft.LockApp",
            "Microsoft.Win32WebViewHost", "Microsoft.XboxGameCallableUI", "Microsoft.MicrosoftEdgeDevToolsClient", "Microsoft.Ink.",
            "Microsoft.DesktopAppInstaller", "Microsoft.Winget", "Microsoft.ApplicationCompatibilityEnhancements", "Microsoft.WidgetsPlatformRuntime",
            "Microsoft.MicrosoftEdge.", "Microsoft.MicrosoftEdge_", "Microsoft.LanguageExperiencePack", "MicrosoftWindows.", "NcsiUwpApp",
            "Microsoft.StorePurchaseApp", "Microsoft.WindowsStore", "Microsoft.SecHealthUI", "Microsoft.HEIFImageExtension", "Microsoft.HEVCVideoExtension",
            "Microsoft.VP9VideoExtensions", "Microsoft.WebMediaExtensions", "Microsoft.WebpImageExtension", "Microsoft.RawImageExtension", "Microsoft.AV1VideoExtension",
            "Microsoft.MPEG2VideoExtension", "Microsoft.AVCEncoderVideoExtension", "Microsoft.Office.ActionsServer", "Microsoft.WindowsTerminal_8",
        };

        public static List<string> RegisteredPackages()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RepoKey))
                    return k == null ? new List<string>() : k.GetSubKeyNames().ToList();
            }
            catch { return new List<string>(); }
        }

        public static bool IsRegistered(string packageFullName)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(RepoKey + "\\" + packageFullName)) return k != null; }
            catch { return true; }
        }

        private static string RootFolder(string full)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RepoKey + "\\" + full))
                {
                    var v = k == null ? null : k.GetValue("PackageRootFolder") as string;
                    if (!string.IsNullOrEmpty(v)) return Environment.ExpandEnvironmentVariables(v);
                }
            }
            catch { }
            var c = Path.Combine(AppPaths.ProgramFiles, "WindowsApps", full);
            return Directory.Exists(c) ? c : null;
        }

        public static List<InstalledApp> Scan()
        {
            var result = new List<InstalledApp>();
            var windir = AppPaths.Windows;
            var best = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
            foreach (var full in RegisteredPackages())
            {
                // 패키지 전체 이름 = 이름_버전_구조_리소스ID_게시자ID
                var parts = full.Split('_');
                if (parts.Length < 5) continue;
                var name = parts[0];
                if (parts[3].Length > 0) continue; // 언어·배율 전용 패키지 또는 번들
                if (SkipPrefixes.Any(x => name.StartsWith(x, StringComparison.OrdinalIgnoreCase))) continue;
                var loc = RootFolder(full);
                if (string.IsNullOrEmpty(loc) || !Directory.Exists(loc)) continue;
                if (AppPaths.IsUnder(loc, windir)) continue; // 윈도 시스템 앱 (제거 불가)
                var a = new InstalledApp
                {
                    IsStoreApp = true,
                    PackageFullName = full,
                    PackageFamilyName = name + "_" + parts[parts.Length - 1],
                    Version = parts[1],
                    InstallLocation = loc,
                    Id = "store\\" + full,
                };
                var manifest = LoadManifest(loc);
                if (manifest != null)
                {
                    if (Value(manifest, "Framework") == "true" || Value(manifest, "ResourcePackage") == "true") continue;
                    a.Publisher = PublisherCn(IdentityAttr(manifest, "Publisher") ?? "");
                    var pubName = Value(manifest, "PublisherDisplayName");
                    if (!string.IsNullOrEmpty(pubName) && !pubName.StartsWith("ms-resource:")) a.Publisher = pubName;
                    var disp = Value(manifest, "DisplayName");
                    a.Name = string.IsNullOrEmpty(disp) || disp.StartsWith("ms-resource:") ? Friendly(name) : disp;
                }
                else a.Name = Friendly(name);
                try { a.InstallDate = new DirectoryInfo(loc).CreationTime; } catch { }
                InstalledApp prev;
                if (best.TryGetValue(a.PackageFamilyName, out prev) && CompareVersion(prev.Version, a.Version) >= 0) continue;
                best[a.PackageFamilyName] = a;
            }
            foreach (var a in best.Values)
            {
                lock (FamilyToName) FamilyToName[a.PackageFamilyName] = a.Name;
                result.Add(a);
            }
            return result;
        }

        /// <summary>Microsoft.BingWeather → Bing Weather 처럼 읽기 쉽게</summary>
        public static string Friendly(string id)
        {
            var s = id;
            int dot = s.LastIndexOf('.');
            if (dot >= 0 && dot < s.Length - 1) s = s.Substring(dot + 1);
            return Regex.Replace(s, "([a-z])([A-Z])", "$1 $2");
        }

        private static int CompareVersion(string x, string y)
        {
            Version a, b;
            if (System.Version.TryParse(x, out a) && System.Version.TryParse(y, out b)) return a.CompareTo(b);
            return string.CompareOrdinal(x, y);
        }

        private static XmlDocument LoadManifest(string loc)
        {
            try
            {
                var p = Path.Combine(loc, "AppxManifest.xml");
                if (!File.Exists(p)) return null;
                var doc = new XmlDocument();
                doc.Load(p);
                return doc;
            }
            catch { return null; }
        }

        private static string Value(XmlDocument doc, string local)
        {
            foreach (XmlNode n in doc.GetElementsByTagName(local))
                if (n.ParentNode != null && n.ParentNode.LocalName == "Properties") return n.InnerText.Trim();
            return null;
        }

        private static string IdentityAttr(XmlDocument doc, string attr)
        {
            foreach (XmlNode n in doc.GetElementsByTagName("Identity"))
            {
                var e = n as XmlElement;
                if (e != null && e.ParentNode != null && e.ParentNode.LocalName == "Package") return e.GetAttribute(attr);
            }
            return null;
        }

        private static string PublisherCn(string p)
        {
            var m = Regex.Match(p, @"CN=([^,]+)");
            return m.Success ? m.Groups[1].Value.Trim().Trim('"') : p;
        }
    }

    /// <summary>프로그램 제거 — 각 프로그램의 제거 프로그램을 차례로 실행 (여러 개 한꺼번에)</summary>
    public static class Uninstaller
    {
        public sealed class Plan
        {
            public string File;
            public string Args;
            public bool Quiet;
            public bool Store;
            public string Text;
        }

        public static Plan MakePlan(InstalledApp a, bool quiet)
        {
            if (a.IsStoreApp)
                return new Plan { Store = true, Text = "스토어 앱 제거" };
            if (a.IsMsi)
                return new Plan { File = "msiexec.exe", Args = "/x " + a.MsiCode + (quiet ? " /passive /norestart" : ""), Quiet = quiet, Text = "MSI 제거" + (quiet ? " (진행 막대만)" : "") };
            string file, args;
            if (quiet && a.QuietUninstallString.Length > 0)
            {
                CmdLine.Split(a.QuietUninstallString, out file, out args);
                return new Plan { File = AppPaths.Expand(file), Args = args, Quiet = true, Text = "조용히 제거" };
            }
            CmdLine.Split(a.UninstallString.Length > 0 ? a.UninstallString : a.QuietUninstallString, out file, out args);
            file = AppPaths.Expand(file);
            var exeName = Path.GetFileName(file).ToLowerInvariant();
            // MsiExec /I{GUID} 로 적힌 경우 → 제거(/X)로 고쳐 실행
            if (exeName.StartsWith("msiexec"))
            {
                var m = Regex.Match(args, @"\{[0-9A-Fa-f\-]{36}\}");
                if (m.Success) return new Plan { File = "msiexec.exe", Args = "/x " + m.Value + (quiet ? " /passive /norestart" : ""), Quiet = quiet, Text = "MSI 제거" };
            }
            if (quiet && Regex.IsMatch(exeName, @"^unins\d{3}\.exe$"))
                return new Plan { File = file, Args = (args + " /SILENT /SUPPRESSMSGBOXES /NORESTART").Trim(), Quiet = true, Text = "조용히 제거 (Inno)" };
            // NSIS로 만든 제거 프로그램은 /S로 창 없이 지움 (은행 보안 프로그램 대부분이 NSIS)
            if (quiet && !Regex.IsMatch(args, @"(^|\s)/S(\s|$)") && IsNsis(file))
                return new Plan { File = file, Args = (args + " /S").Trim(), Quiet = true, Text = "조용히 제거 (NSIS)" };
            return new Plan { File = file, Args = args, Quiet = false, Text = "제거 프로그램 실행" };
        }

        /// <summary>NSIS 제거 프로그램인지 — 실행 파일 앞부분(설치 도구 정보)에 'Nullsoft'가 적혀 있음</summary>
        public static bool IsNsis(string file)
        {
            try
            {
                if (string.IsNullOrEmpty(file) || !File.Exists(file)) return false;
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var buf = new byte[(int)Math.Min(fs.Length, 512 * 1024)];
                    int n = fs.Read(buf, 0, buf.Length);
                    return HasBytes(buf, n, NsisMark);
                }
            }
            catch { return false; }
        }

        private static readonly byte[] NsisMark = System.Text.Encoding.ASCII.GetBytes("Nullsoft");

        public static bool HasBytes(byte[] buf, int n, byte[] mark)
        {
            for (int i = 0; i + mark.Length <= n; i++)
            {
                if (buf[i] != mark[0]) continue;
                int j = 1;
                while (j < mark.Length && buf[i + j] == mark[j]) j++;
                if (j == mark.Length) return true;
            }
            return false;
        }

        /// <summary>제거 실행 후 결과 ("삭제 완료" / "취소됨·실패" / 이유). 사용자 응답을 기다리느라 오래 걸릴 수 있음</summary>
        public static string Run(InstalledApp a, bool quiet, CancellationToken ct, Action<string> status)
        {
            if (a.IsOrphan)
            {
                var err = AppScanner.RemoveOrphanEntry(a);
                return err == null ? "목록에서 정리함" : "실패 — " + err;
            }
            var plan = MakePlan(a, quiet);
            if (plan.Store) return RemoveStoreApp(a, status);
            if (string.IsNullOrEmpty(plan.File)) return "실패 — 제거 방법을 찾지 못함";
            try
            {
                if (status != null) status(plan.Text);
                var psi = new ProcessStartInfo(plan.File, plan.Args) { UseShellExecute = true };
                var wd = Path.GetDirectoryName(plan.File);
                if (!string.IsNullOrEmpty(wd) && Directory.Exists(wd)) psi.WorkingDirectory = wd;
                using (var p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        while (!p.WaitForExit(500))
                            if (ct.IsCancellationRequested) return "건너뜀";
                    }
                }
                // NSIS 등은 임시 폴더로 복사한 제거기를 띄우고 바로 끝남 → 목록에서 사라질 때까지 최대 10분 기다림
                var until = DateTime.Now.AddMinutes(10);
                while (AppScanner.StillInstalled(a) && DateTime.Now < until && !ct.IsCancellationRequested)
                {
                    if (!AnyUninstallerRunning()) break;
                    Thread.Sleep(700);
                }
                Thread.Sleep(300);
                return AppScanner.StillInstalled(a) ? "취소됨 또는 실패" : "삭제 완료";
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) return "취소됨 (사용자 계정 컨트롤에서 '아니요')";
                return "실패 — " + ex.Message;
            }
            catch (Exception ex) { return "실패 — " + ex.Message; }
        }

        private static readonly Regex UninstallerName = new Regex(@"^(unins\d{3}|uninst(all)?|uninstaller|au_|un_a|un_[a-z]|msiexec|setup|uninstall.*)$", RegexOptions.IgnoreCase);

        private static bool AnyUninstallerRunning()
        {
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try { if (UninstallerName.IsMatch(p.ProcessName) && p.ProcessName.ToLowerInvariant() != "msiexec") return true; }
                    catch { }
                    finally { p.Dispose(); }
                }
                // msiexec는 서비스로 늘 떠 있을 수 있어 제외 — 대신 잠깐 더 기다림
            }
            catch { }
            return false;
        }

        /// <summary>
        /// 스토어 앱 제거 — 윈도우 패키지 관리자(PackageManager)를 직접 부름. PowerShell 같은 숨긴 명령은 쓰지 않음 (백신 오탐 방지).
        /// 막히면 윈도우 설정의 앱 목록을 열어 직접 지우게 안내
        /// </summary>
        private static string RemoveStoreApp(InstalledApp a, Action<string> status)
        {
            if (status != null) status("스토어 앱 제거");
            try
            {
                var err = StoreRemover.Remove(a.PackageFullName);
                if (err != null) Log.Write("스토어 앱 제거 오류: " + err);
            }
            catch (Exception ex) { Log.Write("스토어 앱 제거 실패: " + ex.Message); }
            if (!StoreApps.IsRegistered(a.PackageFullName)) return "삭제 완료";
            Shell.Open("ms-settings:appsfeatures");
            return "자동으로 못 지웠어요 — 열린 윈도 설정에서 지워 주세요";
        }
    }

    /// <summary>제거 후 남은 폴더 찾기 (Revo '안전' 단계와 같은 수준 — 이름이 정확히 같은 폴더만)</summary>
    public static class Leftovers
    {
        public sealed class Item
        {
            public string Path;
            public long Size;
            public bool Checked = true;
        }

        private static readonly HashSet<string> Never = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft", "Windows", "Common Files", "Microsoft Shared", "Package Cache", "Packages", "Temp", "Programs", "Google", "Mozilla",
            "Adobe", "Intel", "AMD", "NVIDIA", "NVIDIA Corporation", "Realtek", "Apple", "Microsoft.NET", "WindowsApps", "Steam", "Epic Games",
            "Kakao", "Naver", "Hnc", "HNC", "Hancom", "Samsung", "LG", "Dell", "HP", "Lenovo", "ASUS", "Package", "Installer", "Downloaded Installations",
            "Microsoft Office", "Office", "Internet Explorer", "Windows Defender", "Windows Mail", "Windows Media Player", "Windows NT", "Reference Assemblies",
        };

        public static List<Item> Find(InstalledApp a, IEnumerable<InstalledApp> stillInstalled)
        {
            var names = new List<string>();
            Action<string> addName = n =>
            {
                if (string.IsNullOrWhiteSpace(n)) return;
                n = n.Trim();
                if (n.Length < 3 || Never.Contains(n)) return;
                if (!names.Contains(n, StringComparer.OrdinalIgnoreCase)) names.Add(n);
            };
            addName(a.Name);
            addName(Regex.Replace(a.Name, @"\s*[\(\[]?v?\d+(\.\d+)+.*$", "")); // 버전 떼기
            addName(Regex.Replace(a.Name, @"\s*\(.*\)\s*$", ""));
            if (!string.IsNullOrEmpty(a.InstallLocation)) addName(Path.GetFileName(a.InstallLocation));

            var roots = new[] { AppPaths.ProgramFiles, AppPaths.ProgramFilesX86, AppPaths.ProgramData, AppPaths.Roaming, AppPaths.Local, Path.Combine(AppPaths.Local, "Programs") };
            var keep = stillInstalled.Where(x => !string.IsNullOrEmpty(x.InstallLocation) && x.Id != a.Id).Select(x => x.InstallLocation).ToList();
            var found = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string> consider = p =>
            {
                if (string.IsNullOrEmpty(p) || !Directory.Exists(p) || !seen.Add(p)) return;
                var leaf = Path.GetFileName(p.TrimEnd('\\'));
                if (Never.Contains(leaf)) return;
                foreach (var r in roots) if (string.Equals(p.TrimEnd('\\'), (r ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                // 다른 설치 프로그램이 쓰는 폴더면 건드리지 않음
                if (keep.Any(k => AppPaths.IsUnder(k, p) || AppPaths.IsUnder(p, k))) return;
                int c = 0;
                long size = Files.DirSize(p, null, ref c);
                found.Add(new Item { Path = p, Size = size });
            };
            if (!string.IsNullOrEmpty(a.InstallLocation)) consider(a.InstallLocation);
            foreach (var r in roots)
            {
                if (string.IsNullOrEmpty(r)) continue;
                foreach (var n in names)
                {
                    consider(Path.Combine(r, n));
                    if (!string.IsNullOrEmpty(a.Publisher) && !Never.Contains(a.Publisher)) consider(Path.Combine(r, a.Publisher, n));
                }
            }
            return found;
        }
    }
}
