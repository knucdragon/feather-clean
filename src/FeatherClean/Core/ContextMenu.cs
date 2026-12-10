using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace FeatherClean.Core
{
    /// <summary>탐색기 오른쪽 클릭 메뉴 항목 하나 (같은 프로그램이 여러 곳에 붙인 것은 하나로 묶음)</summary>
    public sealed class MenuEntry
    {
        public string Key = "";
        public string Reg = "";           // 레지스트리에 적힌 원래 이름 (셸 확장 키 이름·명령 이름)
        public string Name = "";
        public string Publisher = "";
        public string File = "";          // 실행 파일·DLL
        public string Clsid;              // 셸 확장 (끄기 = Blocked 목록에 넣음)
        public List<string> VerbPaths = new List<string>(); // 메뉴 명령 (끄기 = LegacyDisable)
        public SortedSet<string> Where = new SortedSet<string>();
        public bool Enabled = true;
        public bool MachineOff;           // 관리자·회사 정책이 꺼 둠 — 관리자 권한 없이는 켤 수 없음
        public bool Extended;             // Shift를 누른 채 오른쪽 클릭할 때만 보임
        public bool Packaged;             // 윈도우 11 새 메뉴에 붙는 앱 패키지 항목
        public bool IsWindows;            // 윈도우·마이크로소프트 기본 항목
        public string KindLabel { get { return Clsid != null ? (Packaged ? "새 메뉴" : "셸 확장") : "메뉴 명령"; } }
    }

    /// <summary>
    /// 오른쪽 클릭 메뉴 정리 — 모두 이 사용자 설정(HKCU)만 바꿔 관리자 권한 없이 끄고 켬, 언제든 되돌릴 수 있음.
    /// 셸 확장: Shell Extensions\Blocked 목록에 CLSID를 넣어 끔 (ShellExView와 같은 방식)
    /// 메뉴 명령: 그 명령 키에 LegacyDisable 값을 넣어 숨김
    /// </summary>
    public static class ContextMenus
    {
        private const string BlockedKey = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";

        private static readonly string[][] Locations =
        {
            new[] { "*", "파일" }, new[] { "AllFilesystemObjects", "파일·폴더" }, new[] { "Directory", "폴더" }, new[] { "Folder", "폴더" },
            new[] { @"Directory\Background", "폴더 빈 곳" }, new[] { "DesktopBackground", "바탕 화면" }, new[] { "Drive", "드라이브" },
        };

        // 윈도우 기본 명령 이름 (메뉴 정리 대상이 아님)
        private static readonly HashSet<string> BuiltinVerbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "open", "opennew", "openas", "edit", "print", "printto", "find", "explore", "runas", "runasuser", "cmd", "pintohome", "pintostartscreen",
            "UpdateEncryptionSettings", "UpdateEncryptionSettingsWork", "Powershell", "ShowGrid", "Display", "Personalize", "properties", "play", "preview",
        };

        // 윈도우가 넣어 두는 항목 이름 (파일 정보로 가리지 못할 때 대비)
        private static readonly HashSet<string> WindowsNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "EPP", "Sharing", "ModernSharing", "WorkFolders", "Library Location", "PintoStartScreen", "Offline Files", "BriefcaseMenu", "SendTo",
            "Open With", "Open With EncryptionMenu", "OpenContainingFolderMenu", "CopyAsPathMenu", "EncryptionMenu", "Compatibility", "CscMenu",
            "WSL", "EditStickers", "DesktopSlideshow", "opennewprocess", "opennewtab", "opennewwindow", "pintohomefile",
        };

        // 윈도우 11 새 메뉴의 기본 항목 (CLSID가 널리 알려진 것만)
        private static readonly string[][] WindowsModern =
        {
            new[] { "{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", "Copilot에 물어보기" },
            new[] { "{E2BF9676-5F8F-435C-97EB-11607A5BEDF7}", "공유" },
        };

        public static List<MenuEntry> Scan()
        {
            var map = new Dictionary<string, MenuEntry>(StringComparer.OrdinalIgnoreCase);
            if (!Env.IsWindows) return new List<MenuEntry>();
            var blockedUser = Blocked(RegistryHive.CurrentUser);
            var blockedMachine = Blocked(RegistryHive.LocalMachine);
            using (var cr = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, RegistryView.Registry64))
            {
                foreach (var loc in Locations)
                {
                    try { ReadHandlers(cr, loc[0], loc[1], map); } catch (Exception ex) { Log.Write("셸 확장 읽기 실패 " + loc[0] + ": " + ex.Message); }
                    try { ReadVerbs(cr, loc[0], loc[1], map); } catch (Exception ex) { Log.Write("메뉴 명령 읽기 실패 " + loc[0] + ": " + ex.Message); }
                }
                try { ReadPackaged(map); } catch (Exception ex) { Log.Write("새 메뉴 항목 읽기 실패: " + ex.Message); }
                foreach (var w in WindowsModern)
                {
                    if (map.ContainsKey("x|" + w[0])) continue;
                    bool exists;
                    using (var ck = cr.OpenSubKey(@"CLSID\" + w[0])) exists = ck != null;
                    if (!exists && !blockedUser.Contains(w[0])) continue; // 이 PC에 없는 기능
                    map["x|" + w[0]] = new MenuEntry { Key = "x|" + w[0], Clsid = w[0], Name = w[1], Publisher = "Microsoft", Packaged = true, IsWindows = true, Where = new SortedSet<string> { "파일" } };
                }
            }
            foreach (var e in map.Values)
            {
                if (e.Clsid != null)
                {
                    e.MachineOff = blockedMachine.Contains(e.Clsid);
                    e.Enabled = !e.MachineOff && !blockedUser.Contains(e.Clsid);
                }
                if (!e.IsWindows)
                {
                    var f = e.File ?? "";
                    e.IsWindows = (f.Length > 0 && AppPaths.IsUnder(f, AppPaths.Windows)) || e.Publisher.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0
                        || WindowsNames.Contains(e.Reg) || e.Reg.StartsWith(".") || f.IndexOf(@"\Windows Defender\", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            return map.Values.OrderBy(e => e.IsWindows).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static HashSet<string> Blocked(RegistryHive hive)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(BlockedKey))
                    if (k != null) foreach (var n in k.GetValueNames()) set.Add(NormClsid(n));
            }
            catch { }
            return set;
        }

        private static readonly Regex GuidRx = new Regex(@"^\{?[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}?$");

        public static string NormClsid(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = s.Trim();
            if (!GuidRx.IsMatch(s)) return s;
            return "{" + s.Trim('{', '}').ToUpperInvariant() + "}";
        }

        private static void ReadHandlers(RegistryKey cr, string loc, string where, Dictionary<string, MenuEntry> map)
        {
            using (var k = cr.OpenSubKey(loc + @"\shellex\ContextMenuHandlers"))
            {
                if (k == null) return;
                foreach (var name in k.GetSubKeyNames())
                {
                    string clsid = null;
                    using (var h = k.OpenSubKey(name)) clsid = h == null ? null : h.GetValue("") as string;
                    if (string.IsNullOrEmpty(clsid) || !GuidRx.IsMatch(clsid.Trim())) clsid = name;
                    if (!GuidRx.IsMatch(clsid.Trim())) continue;
                    clsid = NormClsid(clsid);
                    var key = "x|" + clsid;
                    MenuEntry e;
                    if (!map.TryGetValue(key, out e))
                    {
                        e = new MenuEntry { Key = key, Clsid = clsid, Reg = name.Trim() };
                        string dll = "", friendly = "";
                        using (var c = cr.OpenSubKey(@"CLSID\" + clsid))
                        {
                            if (c != null)
                            {
                                friendly = c.GetValue("") as string ?? "";
                                using (var ip = c.OpenSubKey("InprocServer32")) dll = ip == null ? "" : AppPaths.Expand(ip.GetValue("") as string ?? "").Trim('"');
                            }
                        }
                        if (dll.Length > 0 && !Path.IsPathRooted(dll)) dll = Path.Combine(Environment.SystemDirectory, dll);
                        e.File = dll;
                        e.Publisher = dll.Length > 0 ? FileMeta.Company(dll) : "";
                        var product = dll.Length > 0 ? FileMeta.Product(dll) : "";
                        if (product.IndexOf("Operating System", StringComparison.OrdinalIgnoreCase) >= 0) product = ""; // 윈도우 DLL은 모두 같은 제품 이름
                        var clean = name.Trim().TrimStart('.', '!', ' ', '_');
                        e.Name = FirstGood(product, GuidRx.IsMatch(clean) ? null : clean, friendly, dll.Length > 0 ? Path.GetFileNameWithoutExtension(dll) : null, clsid);
                        map[key] = e;
                    }
                    e.Where.Add(where);
                }
            }
        }

        /// <summary>CLSID가 가리키는 DLL (윈도우 기본 명령인지 가리는 데 씀)</summary>
        private static string DllOf(RegistryKey cr, string clsid)
        {
            if (string.IsNullOrEmpty(clsid) || !GuidRx.IsMatch(clsid.Trim())) return "";
            try
            {
                using (var ip = cr.OpenSubKey(@"CLSID\" + NormClsid(clsid) + @"\InprocServer32"))
                {
                    var dll = ip == null ? "" : AppPaths.Expand(ip.GetValue("") as string ?? "").Trim('"');
                    if (dll.Length > 0 && !Path.IsPathRooted(dll)) dll = Path.Combine(Environment.SystemDirectory, dll);
                    return dll;
                }
            }
            catch { return ""; }
        }

        private static void ReadVerbs(RegistryKey cr, string loc, string where, Dictionary<string, MenuEntry> map)
        {
            using (var k = cr.OpenSubKey(loc + @"\shell"))
            {
                if (k == null) return;
                foreach (var verb in k.GetSubKeyNames())
                {
                    if (BuiltinVerbs.Contains(verb)) continue;
                    using (var v = k.OpenSubKey(verb))
                    {
                        if (v == null) continue;
                        if (v.GetValue("ProgrammaticAccessOnly") != null) continue; // 원래 메뉴에 안 보이는 것
                        string cmd = "";
                        using (var c = v.OpenSubKey("command")) if (c != null) cmd = c.GetValue("") as string ?? "";
                        bool sub;
                        using (var sk = v.OpenSubKey("shell")) sub = sk != null;
                        var ech = v.GetValue("ExplorerCommandHandler") as string;
                        bool handler = ech != null || v.GetValue("SubCommands") != null || sub;
                        if (cmd.Length == 0 && !handler) continue;
                        var exe = cmd.Length > 0 ? CmdLine.ExeOf(cmd) : DllOf(cr, ech);
                        var key = "v|" + verb.ToLowerInvariant() + "|" + exe.ToLowerInvariant();
                        MenuEntry e;
                        if (!map.TryGetValue(key, out e))
                        {
                            var text = Indirect(v.GetValue("MUIVerb") as string) ?? Indirect(v.GetValue("") as string);
                            e = new MenuEntry { Key = key, Reg = verb, File = exe, Publisher = exe.Length > 0 && File.Exists(exe) ? FileMeta.Company(exe) : "" };
                            e.Name = FirstGood(text == null ? null : text.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&"), verb);
                            map[key] = e;
                        }
                        e.VerbPaths.Add(loc + @"\shell\" + verb);
                        e.Where.Add(where);
                        if (v.GetValue("Extended") != null) e.Extended = true;
                        if (v.GetValue("LegacyDisable") != null)
                        {
                            e.Enabled = false;
                            if (!HasValue(RegistryHive.CurrentUser, loc + @"\shell\" + verb, "LegacyDisable")) e.MachineOff = true;
                        }
                    }
                }
            }
        }

        /// <summary>윈도우 11 새 메뉴 — 앱 패키지 매니페스트의 FileExplorerContextMenus</summary>
        private static void ReadPackaged(Dictionary<string, MenuEntry> map)
        {
            foreach (var full in StoreApps.RegisteredPackages())
            {
                var parts = full.Split('_');
                if (parts.Length < 5 || parts[3].Length > 0) continue;
                var loc = StoreApps.RootFolder(full);
                if (string.IsNullOrEmpty(loc)) continue;
                // 매니페스트를 다 읽기 전에 메뉴 항목이 있는지만 빠르게 봄
                try { var mf = Path.Combine(loc, "AppxManifest.xml"); if (!File.Exists(mf) || File.ReadAllText(mf).IndexOf("FileExplorerContextMenus", StringComparison.Ordinal) < 0) continue; }
                catch { continue; }
                var doc = StoreApps.LoadManifest(loc);
                if (doc == null) continue;
                foreach (XmlNode menus in doc.GetElementsByTagName("*"))
                {
                    if (menus.LocalName != "FileExplorerContextMenus") continue;
                    foreach (XmlNode it in menus.ChildNodes)
                    {
                        if (it.LocalName != "ItemType" || it.Attributes == null) continue;
                        var type = it.Attributes["Type"] == null ? "*" : it.Attributes["Type"].Value;
                        foreach (XmlNode vb in it.ChildNodes)
                        {
                            if (vb.LocalName != "Verb" || vb.Attributes == null || vb.Attributes["Clsid"] == null) continue;
                            var clsid = NormClsid(vb.Attributes["Clsid"].Value);
                            var key = "x|" + clsid;
                            MenuEntry e;
                            if (!map.TryGetValue(key, out e))
                            {
                                var name = Display(doc, parts[0]);
                                var pub = Publisher(doc);
                                e = new MenuEntry { Key = key, Clsid = clsid, Packaged = true, Name = name, Publisher = pub, File = loc };
                                map[key] = e;
                            }
                            e.Packaged = true;
                            e.Where.Add(type == "Directory" ? "폴더" : type == "Directory\\Background" ? "폴더 빈 곳" : "파일");
                        }
                    }
                }
            }
        }

        private static string Display(XmlDocument doc, string fallback)
        {
            foreach (XmlNode n in doc.GetElementsByTagName("DisplayName"))
                if (n.ParentNode != null && n.ParentNode.LocalName == "Properties" && !n.InnerText.StartsWith("ms-resource:")) return n.InnerText.Trim();
            return StoreApps.Friendly(fallback);
        }

        private static string Publisher(XmlDocument doc)
        {
            foreach (XmlNode n in doc.GetElementsByTagName("PublisherDisplayName"))
                if (!n.InnerText.StartsWith("ms-resource:")) return n.InnerText.Trim();
            return "";
        }

        private static string FirstGood(params string[] xs)
        {
            foreach (var x in xs) if (!string.IsNullOrWhiteSpace(x) && !x.StartsWith("@")) return x.Trim();
            return xs.LastOrDefault(x => !string.IsNullOrEmpty(x)) ?? "";
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int SHLoadIndirectString(string source, StringBuilder buf, int size, IntPtr reserved);

        /// <summary>"@shell32.dll,-8506" 같은 글자를 실제 글자로</summary>
        private static string Indirect(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            if (!s.StartsWith("@")) return s;
            try
            {
                var sb = new StringBuilder(512);
                return SHLoadIndirectString(s, sb, sb.Capacity, IntPtr.Zero) == 0 ? sb.ToString() : null;
            }
            catch { return null; }
        }

        private static bool HasValue(RegistryHive hive, string classPath, string value)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(@"Software\Classes\" + classPath))
                    return k != null && k.GetValue(value) != null;
            }
            catch { return false; }
        }

        /// <summary>켜고 끄기. 성공이면 null</summary>
        public static string SetEnabled(MenuEntry e, bool on)
        {
            try
            {
                if (e.Clsid != null)
                {
                    using (var b = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                    using (var k = b.CreateSubKey(BlockedKey))
                    {
                        if (on) k.DeleteValue(e.Clsid, false);
                        else k.SetValue(e.Clsid, e.Name ?? "", RegistryValueKind.String);
                    }
                    if (on && e.MachineOff)
                    {
                        using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                        using (var k = b.OpenSubKey(BlockedKey, true))
                            if (k != null) k.DeleteValue(e.Clsid, false);
                    }
                }
                foreach (var path in e.VerbPaths)
                {
                    using (var b = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                    {
                        if (!on)
                        {
                            using (var k = b.CreateSubKey(@"Software\Classes\" + path)) k.SetValue("LegacyDisable", "", RegistryValueKind.String);
                            continue;
                        }
                        using (var k = b.OpenSubKey(@"Software\Classes\" + path, true))
                        {
                            if (k != null)
                            {
                                k.DeleteValue("LegacyDisable", false);
                                // 끄려고 우리가 만든 빈 키면 지움 (값·하위 키가 하나도 없을 때만)
                                bool empty = k.ValueCount == 0 && k.SubKeyCount == 0;
                                k.Close();
                                if (empty) b.DeleteSubKey(@"Software\Classes\" + path, false);
                            }
                        }
                        if (e.MachineOff)
                        {
                            using (var m = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                            using (var k = m.OpenSubKey(@"Software\Classes\" + path, true))
                                if (k != null) k.DeleteValue("LegacyDisable", false);
                        }
                    }
                }
                e.Enabled = on;
                if (on) e.MachineOff = false;
                return null;
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (System.Security.SecurityException) { return "관리자 권한이 필요해요"; }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>탐색기 다시 시작 — 셸 확장은 탐색기가 다시 켜져야 바뀐 게 보이기도 함</summary>
        public static void RestartExplorer()
        {
            foreach (var p in Process.GetProcessesByName("explorer"))
            {
                try { p.Kill(); p.WaitForExit(5000); } catch { }
                finally { p.Dispose(); }
            }
            // 보통은 윈도우가 알아서 다시 켬 — 5초 안에 안 켜지면 직접 켬
            var until = DateTime.Now.AddSeconds(5);
            while (DateTime.Now < until)
            {
                Thread.Sleep(500);
                var ps = Process.GetProcessesByName("explorer");
                bool up = ps.Length > 0;
                foreach (var x in ps) x.Dispose();
                if (up) return;
            }
            try { Process.Start(Path.Combine(AppPaths.Windows, "explorer.exe")); } catch { }
        }
    }
}
