using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace FeatherClean.Core
{
    public enum TraceKind { Certificate, Folder, Startup }

    /// <summary>은행·공공 보안 프로그램이 지운 뒤에도 남긴 것 — 루트 인증서, 제조사 폴더, 자동 실행 항목</summary>
    public sealed class SecurityTrace
    {
        public TraceKind Kind;
        public string Title = "";
        public string Detail = "";
        public string Owner = "";      // 넣은 프로그램
        public string Path;            // 폴더
        public string Thumbprint;      // 인증서
        public bool Machine;           // 모든 사용자용 — 관리자 권한 필요
        public long Size;
        public StartupItem Startup;
        public bool Checked = true;

        public bool NeedsAdmin { get { return Kind == TraceKind.Startup ? Startup != null && Startup.NeedsAdmin : Machine; } }
        public string Key { get { return Kind + "|" + (Thumbprint ?? Path ?? (Startup != null ? Startup.Key : Title)) + "|" + Machine; } }

        public string KindLabel
        {
            get
            {
                switch (Kind)
                {
                    case TraceKind.Certificate: return "인증서";
                    case TraceKind.Folder: return "폴더";
                    default: return Startup == null ? "자동 실행" : Startup.KindLabel;
                }
            }
        }
    }

    /// <summary>업무에 쓰려고 남겨 둘 보안 프로그램 (이름 목록을 설정에 저장 — 구라제거기의 '업무용 프로그램'과 같은 역할)</summary>
    public static class SecurityKeep
    {
        private const string K = "securityKeep";

        public static List<string> All()
        {
            return Settings.Get(K, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        public static bool Has(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return All().Any(x => string.Equals(x, name.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public static void Set(string name, bool keep)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var list = All().Where(x => !string.Equals(x, name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            if (keep) list.Add(name.Trim());
            Settings.Set(K, string.Join("\n", list));
        }
    }

    public static class SecurityTraces
    {
        private sealed class Rule
        {
            public Regex Match;   // 인증서 이름 또는 폴더 이름
            public string Owner;
            public Regex App;     // 이 프로그램이 아직 설치돼 있으면 건드리지 않음
        }

        private static Rule R(string match, string owner, string app)
        {
            const RegexOptions o = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            return new Rule { Match = new Regex(match, o), Owner = owner, App = new Regex(app, o) };
        }

        // 보안 프로그램이 PC에 넣는 루트 인증서 (스스로 서명한 것만 봄)
        // 이름 근거: palant.info 2023.2 'Weakening TLS protection, South Korean style' 표 + 제조사 이름
        // 공동인증서 발급 기관(yessign·SignKorea·CrossCert·KISA 등)은 넣지 않음
        private static readonly Rule[] CertRules =
        {
            R(@"ASTxRoot|AhnLab Safe Transaction", "AhnLab Safe Transaction", @"AhnLab Safe Transaction|ASTx|AhnLab Online Security"),
            R(@"iniLINE|CrossEX", "TouchEn nxKey·CrossEX", @"TouchEn|CrossEX|iniLINE|RaonSecure"),
            R(@"INTEREZEN|IPinside", "IPinside", @"IPinside|Interezen|LWS Agent"),
            R(@"LumenSoft|KeySharp", "KeySharp CertRelay", @"KeySharp|LumenSoft"),
            R(@"WIZVERA|Veraport|Delfino", "Veraport·Delfino", @"Veraport|WIZVERA|Delfino"),
            R(@"RaonSecure|TouchEn|nxKey", "TouchEn nxKey", @"TouchEn|RaonSecure"),
            R(@"AnySign|SoftForum|Hancom ?WITH", "AnySign4PC", @"AnySign|SoftForum|한컴위드|Xecure"),
            R(@"MagicLine|DreamSecurity", "MagicLine4NX", @"MagicLine|DreamSecurity"),
            R(@"INITECH|CrossWeb|INISAFE", "INISAFE CrossWeb EX", @"INISAFE|CrossWeb|INITECH"),
            R(@"nProtect|INCA ?Internet", "nProtect", @"nProtect|INCA"),
            R(@"e-?Page ?SAFER", "e-PageSAFER", @"e-?PageSAFER"),
        };

        // 제조사 폴더 — 보안 프로그램만 만드는 회사이거나, 보안 프로그램 전용 하위 폴더만
        private static readonly Rule[] FolderRules =
        {
            R(@"^RaonSecure$|^TouchEn$", "TouchEn nxKey", @"TouchEn|RaonSecure|KeySharp"),
            R(@"^Wizvera$|^Veraport|^Delfino", "Veraport·Delfino", @"Veraport|WIZVERA|Delfino"),
            R(@"^INCA ?Internet$|^nProtect", "nProtect", @"nProtect|INCA"),
            R(@"^DreamSecurity$|^MagicLine", "MagicLine4NX", @"MagicLine|DreamSecurity"),
            R(@"^SoftForum$|^AnySign", "AnySign4PC", @"AnySign|SoftForum|Xecure|한컴위드"),
            R(@"^INITECH$|^CrossWeb", "INISAFE CrossWeb EX", @"INISAFE|CrossWeb|INITECH"),
            R(@"^iniLINE$|^CrossEX", "CrossEX", @"CrossEX|iniLINE|TouchEn"),
            R(@"^Interezen$|^IPinside", "IPinside", @"IPinside|Interezen|LWS Agent"),
            R(@"^Lumensoft$|^KeySharp", "KeySharp CertRelay", @"KeySharp|LumenSoft|TouchEn"),
            R(@"^KSign$", "KSign", @"KSign|케이사인"),
            R(@"^Safe Transaction$|^ASTx$", "AhnLab Safe Transaction", @"AhnLab Safe Transaction|ASTx|AhnLab Online Security"),
        };

        private static readonly string[] Roots =
        {
            AppPaths.ProgramFiles, AppPaths.ProgramFilesX86, AppPaths.ProgramData, AppPaths.Roaming, AppPaths.Local,
            Path.Combine(AppPaths.User, "AppData", "LocalLow"),
        };

        private static bool StillInstalled(Rule r, IList<InstalledApp> apps)
        {
            return apps != null && apps.Any(a => r.App.IsMatch(a.Name + " " + a.Publisher));
        }

        public static List<SecurityTrace> Scan(IList<InstalledApp> apps, IList<StartupItem> startups)
        {
            var list = new List<SecurityTrace>();
            if (!Env.IsWindows) return list;
            try { list.AddRange(Certificates(apps)); } catch (Exception ex) { Log.Write("인증서 읽기 실패: " + ex.Message); }
            try { list.AddRange(Folders(apps)); } catch (Exception ex) { Log.Write("보안 폴더 찾기 실패: " + ex.Message); }
            try { list.AddRange(StartupLeftovers(apps, startups)); } catch (Exception ex) { Log.Write("보안 자동 실행 찾기 실패: " + ex.Message); }
            return list;
        }

        // ───────────── 루트 인증서 ─────────────
        private static List<SecurityTrace> Certificates(IList<InstalledApp> apps)
        {
            var found = new List<SecurityTrace>();
            var machine = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var loc in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
            {
                X509Store st = null;
                try
                {
                    st = new X509Store(StoreName.Root, loc);
                    st.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                    foreach (var c in st.Certificates)
                    {
                        try
                        {
                            if (loc == StoreLocation.LocalMachine) machine.Add(c.Thumbprint);
                            else if (machine.Contains(c.Thumbprint)) continue; // 사용자 저장소에는 PC 전체 것도 함께 보임
                            if (!string.Equals(c.Subject, c.Issuer, StringComparison.OrdinalIgnoreCase)) continue; // 스스로 서명한 루트만
                            var rule = CertRules.FirstOrDefault(r => r.Match.IsMatch(c.Subject));
                            if (rule == null || StillInstalled(rule, apps)) continue;
                            if (found.Any(x => string.Equals(x.Thumbprint, c.Thumbprint, StringComparison.OrdinalIgnoreCase))) continue;
                            var name = c.GetNameInfo(X509NameType.SimpleName, false);
                            found.Add(new SecurityTrace
                            {
                                Kind = TraceKind.Certificate,
                                Title = string.IsNullOrEmpty(name) ? c.Subject : name,
                                Owner = rule.Owner,
                                Thumbprint = c.Thumbprint,
                                Machine = loc == StoreLocation.LocalMachine,
                                Detail = (loc == StoreLocation.LocalMachine ? "모든 사용자" : "이 사용자") + " 인증서 저장소 · " + c.NotBefore.ToString("yyyy.MM.dd") + "~" + c.NotAfter.ToString("yyyy.MM.dd"),
                            });
                        }
                        finally { c.Reset(); }
                    }
                }
                catch (Exception ex) { Log.Write("인증서 저장소 " + loc + ": " + ex.Message); }
                finally { if (st != null) st.Close(); }
            }
            return found;
        }

        /// <summary>인증서 지우기. '이 사용자' 저장소는 윈도우가 지울지 한 번 더 물어봄</summary>
        public static string RemoveCertificate(SecurityTrace t)
        {
            X509Store st = null;
            try
            {
                st = new X509Store(StoreName.Root, t.Machine ? StoreLocation.LocalMachine : StoreLocation.CurrentUser);
                st.Open(OpenFlags.ReadWrite | OpenFlags.OpenExistingOnly);
                var hit = st.Certificates.Find(X509FindType.FindByThumbprint, t.Thumbprint, false);
                foreach (var c in hit) st.Remove(c);
                var left = st.Certificates.Find(X509FindType.FindByThumbprint, t.Thumbprint, false);
                return left.Count == 0 ? null : "지우지 않았어요 (윈도우 확인 창에서 '아니요')";
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (System.Security.Cryptography.CryptographicException ex)
            {
                if (ex.HResult == unchecked((int)0x800704C7)) return "지우지 않았어요 (윈도우 확인 창에서 '아니요')";
                return t.Machine && !Env.IsAdmin ? "관리자 권한이 필요해요" : ex.Message;
            }
            catch (Exception ex) { return ex.Message; }
            finally { if (st != null) st.Close(); }
        }

        // ───────────── 제조사 폴더 ─────────────
        private static List<SecurityTrace> Folders(IList<InstalledApp> apps)
        {
            var found = new List<SecurityTrace>();
            var keepDirs = (apps ?? new List<InstalledApp>()).Where(a => !string.IsNullOrEmpty(a.InstallLocation)).Select(a => a.InstallLocation).ToList();
            foreach (var root in Roots.Where(r => !string.IsNullOrEmpty(r) && Directory.Exists(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                IEnumerable<string> subs;
                try { subs = Directory.EnumerateDirectories(root).ToList(); } catch { continue; }
                var candidates = new List<string>(subs);
                // 안랩은 V3도 같은 폴더를 쓰므로 하위 폴더만 봄
                var ahn = Path.Combine(root, "AhnLab");
                if (Directory.Exists(ahn)) { try { candidates.AddRange(Directory.EnumerateDirectories(ahn)); } catch { } }
                foreach (var dir in candidates)
                {
                    var leaf = Path.GetFileName(dir.TrimEnd('\\'));
                    var rule = FolderRules.FirstOrDefault(r => r.Match.IsMatch(leaf));
                    if (rule == null) continue;
                    if (StillInstalled(rule, apps)) continue;
                    if (keepDirs.Any(k => AppPaths.IsUnder(k, dir) || AppPaths.IsUnder(dir, k))) continue;
                    if (HoldsCertificates(dir)) continue; // 공동인증서 파일이 든 폴더는 절대 건드리지 않음
                    int n = 0;
                    long size = Files.DirSize(dir, null, ref n);
                    bool machine = !AppPaths.IsUnder(dir, AppPaths.User);
                    found.Add(new SecurityTrace
                    {
                        Kind = TraceKind.Folder,
                        Title = leaf,
                        Path = dir,
                        Owner = rule.Owner,
                        Machine = machine,
                        Size = size,
                        Detail = dir,
                    });
                }
            }
            return found;
        }

        private static readonly string[] CertFilePatterns = { "signPri.key", "kmPri.key", "*.pfx", "*.p12" };

        /// <summary>폴더 안에 공동인증서·개인 키 파일이 있는지 (NPKI·GPKI 이름 폴더도 포함)</summary>
        public static bool HoldsCertificates(string dir)
        {
            try
            {
                var name = dir.ToUpperInvariant();
                if (name.Contains("NPKI") || name.Contains("GPKI") || name.Contains("EPKI")) return true;
                foreach (var p in CertFilePatterns)
                    if (Directory.EnumerateFiles(dir, p, SearchOption.AllDirectories).Any()) return true;
                if (Directory.EnumerateDirectories(dir, "*PKI*", SearchOption.AllDirectories).Any()) return true;
            }
            catch { return true; } // 다 읽지 못하면 안전하게 건드리지 않음
            return false;
        }

        // ───────────── 자동 실행 항목 ─────────────
        private static List<SecurityTrace> StartupLeftovers(IList<InstalledApp> apps, IList<StartupItem> startups)
        {
            var found = new List<SecurityTrace>();
            if (startups == null) return found;
            var installed = (apps ?? new List<InstalledApp>()).Where(a => a.IsSecurityModule).ToList();
            foreach (var s in startups.Where(x => x.Tag == Kb.SecurityTag))
            {
                bool orphan = s.Missing;
                if (!orphan)
                {
                    // 설치 목록에 없는 보안 프로그램이 자동으로 실행되는 경우 (구라제거기도 못 찾는 경우가 있음)
                    var text = s.Name + " " + s.Owner + " " + s.Publisher + " " + s.ExePath;
                    orphan = !installed.Any(a => SameProduct(a, text)) && s.Enabled;
                }
                if (!orphan) continue;
                found.Add(new SecurityTrace
                {
                    Kind = TraceKind.Startup,
                    Title = s.Name,
                    Owner = string.IsNullOrEmpty(s.Owner) ? s.Publisher : s.Owner,
                    Startup = s,
                    Detail = s.KindLabel + (s.Missing ? " · 실행 파일이 없는 남은 항목" : " · 설치 목록에 없이 자동으로 실행돼요") + (string.IsNullOrEmpty(s.ExePath) ? "" : " · " + s.ExePath),
                });
            }
            return found;
        }

        private static bool SameProduct(InstalledApp a, string text)
        {
            if (!string.IsNullOrEmpty(a.InstallLocation) && text.IndexOf(a.InstallLocation.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) >= 0) return true;
            var words = Regex.Split(a.Name + " " + a.Publisher, @"[^A-Za-z0-9가-힣]+").Where(w => w.Length >= 4 && !Common.Contains(w)).ToList();
            return words.Any(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static readonly HashSet<string> Common = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Inc", "Corp", "Corporation", "Ltd", "Service", "Security", "Online", "Agent", "Program", "Files", "With", "64bit", "32bit", "Version", "Client", "Module",
        };

        public static string Remove(SecurityTrace t)
        {
            switch (t.Kind)
            {
                case TraceKind.Certificate: return RemoveCertificate(t);
                case TraceKind.Folder:
                    if (HoldsCertificates(t.Path)) return "인증서 파일이 들어 있어 건드리지 않았어요";
                    if (!Files.ToRecycleBin(new[] { t.Path })) return t.Machine && !Env.IsAdmin ? "관리자 권한이 필요해요" : "휴지통으로 옮기지 못했어요";
                    return Directory.Exists(t.Path) ? "일부 파일이 사용 중이라 남았어요. PC를 다시 시작한 뒤 한 번 더 지워 주세요" : null;
                default:
                    if (t.Startup == null) return null;
                    // 실행 파일이 없는 남은 항목은 지우고, 아직 있는 것은 끄기만 함 ('시작프로그램'에서 다시 켤 수 있게)
                    return t.Startup.Missing ? StartupScanner.Delete(t.Startup) : StartupScanner.SetEnabled(t.Startup, false);
            }
        }
    }

    /// <summary>브라우저 닫기 — 보안 프로그램을 지우거나 쿠키를 정리하기 전에 (브라우저가 파일을 쥐고 있으면 덜 지워짐)</summary>
    public static class Browsers
    {
        public static readonly string[] Names = { "chrome", "msedge", "whale", "firefox", "iexplore", "opera", "brave" };

        public static List<string> Open(IEnumerable<string> only = null)
        {
            var names = new List<string>();
            foreach (var n in only ?? Names)
            {
                Process[] ps = null;
                try
                {
                    ps = Process.GetProcessesByName(n);
                    if (ps.Length > 0) names.Add(Friendly(n));
                }
                catch { }
                finally { if (ps != null) foreach (var p in ps) p.Dispose(); }
            }
            return names;
        }

        public static string Friendly(string n)
        {
            switch (n)
            {
                case "chrome": return "크롬";
                case "msedge": return "엣지";
                case "whale": return "웨일";
                case "firefox": return "파이어폭스";
                case "iexplore": return "인터넷 익스플로러";
                case "opera": return "오페라";
                case "brave": return "브레이브";
                default: return n;
            }
        }

        /// <summary>
        /// 창 닫기 요청을 보내고 기다림(열린 탭은 브라우저가 다음에 되살려 줌).
        /// 창은 다 닫혔는데 백그라운드에 남은 브라우저 프로세스는 끝냄. 아직 창이 열린 브라우저 수를 돌려줌
        /// </summary>
        public static int Close(IEnumerable<string> only = null, int waitMs = 8000)
        {
            var names = (only ?? Names).ToList();
            foreach (var n in names) ForEach(n, p => { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); });
            var until = DateTime.Now.AddMilliseconds(waitMs);
            while (DateTime.Now < until)
            {
                if (Open(names).Count == 0) return 0;
                if (names.All(n => !HasWindow(n))) break;
                Thread.Sleep(400);
            }
            int stillOpen = 0;
            foreach (var n in names)
            {
                if (HasWindow(n)) { stillOpen++; continue; }
                ForEach(n, p => { try { p.Kill(); p.WaitForExit(3000); } catch { } }); // 창 없이 백그라운드에만 남은 것
            }
            return stillOpen;
        }

        private static bool HasWindow(string n)
        {
            bool any = false;
            ForEach(n, p => { if (p.MainWindowHandle != IntPtr.Zero) any = true; });
            return any;
        }

        private static void ForEach(string n, Action<Process> a)
        {
            Process[] ps = null;
            try
            {
                ps = Process.GetProcessesByName(n);
                foreach (var p in ps) { try { a(p); } catch { } }
            }
            catch { }
            finally { if (ps != null) foreach (var p in ps) p.Dispose(); }
        }
    }

    /// <summary>보안 프로그램을 지운 뒤 생길 수 있는 문제 고치기 (구라제거기의 키보드·인터넷 복구와 같은 일)</summary>
    public static class FixTools
    {
        private const string ClassRoot = @"SYSTEM\CurrentControlSet\Control\Class\";
        private const string KeyboardClass = "{4D36E96B-E325-11CE-BFC1-08002BE10318}";
        private const string MouseClass = "{4D36E96F-E325-11CE-BFC1-08002BE10318}";

        /// <summary>키보드·마우스 필터 가운데 드라이버가 없는 것 (보안 프로그램을 덜 지웠을 때 키보드가 안 되는 원인)</summary>
        public static List<string> BrokenFilters()
        {
            var broken = new List<string>();
            foreach (var cls in new[] { KeyboardClass, MouseClass })
                foreach (var f in Filters(cls))
                    if (!DriverExists(f)) broken.Add(f);
            return broken;
        }

        private static List<string> Filters(string cls)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = b.OpenSubKey(ClassRoot + cls))
                {
                    var v = k == null ? null : k.GetValue("UpperFilters") as string[];
                    return v == null ? new List<string>() : v.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                }
            }
            catch { return new List<string>(); }
        }

        public static bool DriverExists(string name)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = b.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name))
                {
                    if (k == null) return false;
                    var image = k.GetValue("ImagePath", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                    var path = ResolveDriver(image, name);
                    return path == null || File.Exists(path);
                }
            }
            catch { return true; } // 확인하지 못하면 건드리지 않음
        }

        private static string ResolveDriver(string image, string name)
        {
            var win = AppPaths.Windows;
            if (string.IsNullOrEmpty(image)) image = @"System32\drivers\" + name + ".sys";
            image = image.Trim('"');
            if (image.StartsWith(@"\??\")) image = image.Substring(4);
            if (image.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) image = Path.Combine(win, image.Substring(12));
            else if (image.StartsWith("%SystemRoot%", StringComparison.OrdinalIgnoreCase)) image = Path.Combine(win, image.Substring(12).TrimStart('\\'));
            else if (image.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase)) image = Path.Combine(win, image);
            if (!Path.IsPathRooted(image)) return null;
            // 32비트로 돌 때는 System32가 SysWOW64로 바뀌므로 Sysnative로 봄
            if (!Environment.Is64BitProcess && Environment.Is64BitOperatingSystem)
            {
                var s32 = Path.Combine(win, "System32");
                if (image.StartsWith(s32, StringComparison.OrdinalIgnoreCase)) image = Path.Combine(win, "Sysnative") + image.Substring(s32.Length);
            }
            return image;
        }

        /// <summary>드라이버가 없는 필터만 빼고, 기본 필터(kbdclass·mouclass)는 꼭 남김. 다시 시작해야 적용됨</summary>
        public static string FixFilters()
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                {
                    foreach (var pair in new[] { new[] { KeyboardClass, "kbdclass" }, new[] { MouseClass, "mouclass" } })
                    {
                        using (var k = b.OpenSubKey(ClassRoot + pair[0], true))
                        {
                            if (k == null) continue;
                            var cur = (k.GetValue("UpperFilters") as string[]) ?? new string[0];
                            var keep = cur.Where(x => !string.IsNullOrWhiteSpace(x) && DriverExists(x)).ToList();
                            if (!keep.Any(x => string.Equals(x, pair[1], StringComparison.OrdinalIgnoreCase))) keep.Add(pair[1]);
                            if (keep.SequenceEqual(cur)) continue;
                            k.SetValue("UpperFilters", keep.ToArray(), RegistryValueKind.MultiString);
                            Log.Write("필터 고침 " + pair[1] + ": " + string.Join(",", cur) + " → " + string.Join(",", keep));
                        }
                    }
                }
                return null;
            }
            catch (UnauthorizedAccessException) { return "관리자 권한이 필요해요"; }
            catch (System.Security.SecurityException) { return "관리자 권한이 필요해요"; }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>인터넷 설정 초기화 (윈속 초기화). 윈도우 기본 명령 netsh를 그대로 실행 — 다시 시작해야 적용됨</summary>
        public static string ResetWinsock()
        {
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), "winsock reset")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                };
                using (var p = Process.Start(psi))
                {
                    var o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(30000);
                    Log.Write("winsock reset: " + p.ExitCode + " " + o.Trim());
                    if (p.ExitCode != 0) return Env.IsAdmin ? "초기화하지 못했어요 (" + p.ExitCode + ")" : "관리자 권한이 필요해요";
                }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
