using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FeatherClean.Core
{
    /// <summary>브라우저 하나의 프로필 하나 (크롬 '개인', 엣지 '업무' 등)</summary>
    public sealed class BrowserProfile
    {
        public string Browser;      // chrome / edge / whale / brave / firefox
        public string BrowserName;  // 크롬 / 엣지 …
        public string Process;      // 열려 있는지 볼 프로세스 이름
        public string Exe;          // 실행 파일 이름 (확장 화면 열기)
        public string Scheme;       // chrome / edge / whale / brave / about
        public string Dir;          // 프로필 폴더
        public string DirName;      // Default, Profile 1 …
        public string Name;         // 사람이 붙인 프로필 이름
        public bool Firefox { get { return Browser == "firefox"; } }

        public string Label { get { return string.IsNullOrEmpty(Name) || Name == DirName ? BrowserName : BrowserName + " · " + Name; } }

        /// <summary>쿠키 파일 (크롬 계열: Network\Cookies, 예전 판: Cookies / 파이어폭스: cookies.sqlite)</summary>
        public string CookieFile
        {
            get
            {
                if (Firefox) return Path.Combine(Dir, "cookies.sqlite");
                var n = Path.Combine(Dir, "Network", "Cookies");
                return File.Exists(n) ? n : Path.Combine(Dir, "Cookies");
            }
        }

        public string CookieTable { get { return Firefox ? "moz_cookies" : "cookies"; } }
        public string HostColumn { get { return Firefox ? "host" : "host_key"; } }
    }

    public static class BrowserProfiles
    {
        private static readonly string[][] Chromium =
        {
            // id, 이름, 프로세스, 실행 파일, 주소 앞부분, User Data 위치(LocalAppData 기준)
            new[] { "chrome", "크롬", "chrome", "chrome.exe", "chrome", @"Google\Chrome\User Data" },
            new[] { "edge", "엣지", "msedge", "msedge.exe", "edge", @"Microsoft\Edge\User Data" },
            new[] { "whale", "웨일", "whale", "whale.exe", "whale", @"Naver\Naver Whale\User Data" },
            new[] { "brave", "브레이브", "brave", "brave.exe", "brave", @"BraveSoftware\Brave-Browser\User Data" },
        };

        public static List<BrowserProfile> All()
        {
            var list = new List<BrowserProfile>();
            if (!Env.IsWindows) return list;
            foreach (var b in Chromium)
            {
                var userData = Path.Combine(AppPaths.Local, b[5]);
                if (!Directory.Exists(userData)) continue;
                Dictionary<string, object> state = null;
                try { var ls = Path.Combine(userData, "Local State"); if (File.Exists(ls)) state = MiniJson.Object(File.ReadAllText(ls)); } catch { }
                IEnumerable<string> dirs;
                try { dirs = Directory.EnumerateDirectories(userData).ToList(); } catch { continue; }
                foreach (var d in dirs)
                {
                    var leaf = Path.GetFileName(d);
                    if (leaf != "Default" && !leaf.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!File.Exists(Path.Combine(d, "Preferences"))) continue;
                    string name = null;
                    var cache = MiniJson.Get(state, "profile.info_cache") as Dictionary<string, object>;
                    object info;
                    if (cache != null && cache.TryGetValue(leaf, out info)) name = MiniJson.Str(info, "name");
                    list.Add(new BrowserProfile { Browser = b[0], BrowserName = b[1], Process = b[2], Exe = b[3], Scheme = b[4], Dir = d, DirName = leaf, Name = name ?? leaf });
                }
            }
            // 파이어폭스
            var ff = Path.Combine(AppPaths.Roaming, @"Mozilla\Firefox\Profiles");
            if (Directory.Exists(ff))
            {
                try
                {
                    foreach (var d in Directory.EnumerateDirectories(ff))
                    {
                        if (!File.Exists(Path.Combine(d, "prefs.js"))) continue;
                        var leaf = Path.GetFileName(d);
                        int dot = leaf.IndexOf('.');
                        list.Add(new BrowserProfile { Browser = "firefox", BrowserName = "파이어폭스", Process = "firefox", Exe = "firefox.exe", Scheme = "about", Dir = d, DirName = leaf, Name = dot >= 0 ? leaf.Substring(dot + 1) : leaf });
                    }
                }
                catch { }
            }
            // 프로필이 하나뿐인 브라우저는 프로필 이름을 붙이지 않음
            foreach (var g in list.GroupBy(p => p.Browser)) if (g.Count() == 1) foreach (var p in g) p.Name = null;
            return list;
        }

        public static bool IsRunning(BrowserProfile p)
        {
            System.Diagnostics.Process[] ps = null;
            try { ps = System.Diagnostics.Process.GetProcessesByName(p.Process); return ps.Length > 0; }
            catch { return false; }
            finally { if (ps != null) foreach (var x in ps) x.Dispose(); }
        }
    }

    /// <summary>사이트 하나의 쿠키 (여러 브라우저·프로필을 합쳐서)</summary>
    public sealed class CookieSite
    {
        public string Site;               // google.com 처럼 등록 도메인
        public long Count;
        public HashSet<string> Browsers = new HashSet<string>();
        public bool Keep;
    }

    public sealed class CookieSource
    {
        public BrowserProfile Profile;
        public long Count;
        public string Error;              // 읽지 못한 이유 (브라우저가 열려 있음 등)
        public Dictionary<string, long> Hosts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class CookieReport
    {
        public List<CookieSource> Sources = new List<CookieSource>();
        public List<CookieSite> Sites = new List<CookieSite>();
        public long Total { get { return Sites.Sum(s => s.Count); } }
    }

    public static class CookieCleaner
    {
        // 로그인 유지 기본값 — 처음 한 번, 쿠키가 있는 사이트만 골라 넣음
        public static readonly string[] DefaultKeep =
        {
            "google.com", "youtube.com", "naver.com", "kakao.com", "daum.net", "microsoft.com", "live.com", "office.com", "microsoftonline.com",
            "github.com", "notion.so", "claude.ai", "anthropic.com", "chatgpt.com", "openai.com", "yu.ac.kr", "slack.com", "zoom.us",
        };

        private const string KeepKey = "cookieKeep";

        public static HashSet<string> KeepList()
        {
            var v = Settings.Get(KeepKey, null);
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (v == null) { foreach (var d in DefaultKeep) set.Add(d); return set; }
            foreach (var x in v.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) set.Add(x.Trim());
            return set;
        }

        public static void SetKeep(string site, bool keep)
        {
            var set = KeepList();
            if (keep) set.Add(site); else set.Remove(site);
            Settings.Set(KeepKey, string.Join("\n", set.OrderBy(x => x)));
        }

        private static readonly HashSet<string> SecondLevel = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "co.kr", "or.kr", "go.kr", "ac.kr", "ne.kr", "re.kr", "pe.kr", "ms.kr", "hs.kr", "es.kr", "sc.kr", "kg.kr", "mil.kr",
            "co.jp", "ne.jp", "or.jp", "ac.jp", "go.jp", "co.uk", "org.uk", "ac.uk", "gov.uk", "com.au", "net.au", "org.au",
            "com.cn", "com.tw", "com.hk", "com.sg", "com.br", "co.nz", "co.in", "com.vn",
        };

        /// <summary>쿠키 도메인 → 사이트 (.mail.google.com → google.com, www.gov.kr → gov.kr, hometax.go.kr·yu.ac.kr처럼 두 단계 끝은 세 단계)</summary>
        public static string SiteOf(string host)
        {
            if (string.IsNullOrEmpty(host)) return "";
            var h = host.Trim().TrimStart('.').ToLowerInvariant();
            if (h.Length == 0) return "";
            System.Net.IPAddress ip;
            if (h == "localhost" || System.Net.IPAddress.TryParse(h, out ip)) return h;
            var parts = h.Split('.');
            if (parts.Length <= 2) return h;
            var last2 = parts[parts.Length - 2] + "." + parts[parts.Length - 1];
            if (SecondLevel.Contains(last2) || (parts[parts.Length - 1] == "kr" && parts[parts.Length - 2].Length <= 2))
                return parts[parts.Length - 3] + "." + last2;
            return last2;
        }

        /// <summary>모든 브라우저의 쿠키를 사이트별로 셈 (읽기만 함)</summary>
        public static CookieReport Scan(List<BrowserProfile> profiles)
        {
            var r = new CookieReport();
            var keep = KeepList();
            var sites = new Dictionary<string, CookieSite>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in profiles)
            {
                var src = new CookieSource { Profile = p };
                r.Sources.Add(src);
                var file = p.CookieFile;
                if (!File.Exists(file)) { src.Error = "쿠키 파일이 없어요"; continue; }
                if (!Sqlite.Available) { src.Error = "이 윈도우에서는 쿠키 파일을 읽을 수 없어요"; continue; }
                try
                {
                    using (var db = Sqlite.Open(file, p.Firefox)) // 파이어폭스 쿠키 파일은 WAL 방식이라 읽을 때도 쓰기 모드로 열어야 함 (읽기만 함)
                        foreach (var kv in db.Pairs("SELECT " + p.HostColumn + ", COUNT(*) FROM " + p.CookieTable + " GROUP BY " + p.HostColumn))
                            src.Hosts[kv.Key] = kv.Value;
                }
                catch (Exception ex)
                {
                    src.Error = BrowserProfiles.IsRunning(p) ? Fmt.J(p.BrowserName, "이", "가") + " 열려 있어서 읽지 못했어요" : "읽지 못했어요 (" + ex.Message + ")";
                    continue;
                }
                foreach (var kv in src.Hosts)
                {
                    src.Count += kv.Value;
                    var site = SiteOf(kv.Key);
                    if (site.Length == 0) continue;
                    CookieSite cs;
                    if (!sites.TryGetValue(site, out cs)) sites[site] = cs = new CookieSite { Site = site, Keep = keep.Contains(site) };
                    cs.Count += kv.Value;
                    cs.Browsers.Add(p.Label);
                }
            }
            r.Sites = sites.Values.OrderByDescending(s => s.Keep).ThenByDescending(s => s.Count).ToList();
            return r;
        }

        /// <summary>남길 사이트를 뺀 나머지 쿠키 지우기. 지우기 전에 쿠키 파일을 백업함. 지운 개수 또는 오류</summary>
        public static int Clean(BrowserProfile p, ISet<string> keepSites, out string error, out string backup)
        {
            error = null;
            backup = null;
            var file = p.CookieFile;
            if (!File.Exists(file)) return 0;
            if (BrowserProfiles.IsRunning(p)) { error = Fmt.J(p.BrowserName, "이", "가") + " 열려 있어요. 닫은 뒤 다시 해 주세요"; return 0; }
            try
            {
                backup = Backup(p, file);
                using (var db = Sqlite.Open(file, true))
                {
                    var hosts = db.Pairs("SELECT " + p.HostColumn + ", COUNT(*) FROM " + p.CookieTable + " GROUP BY " + p.HostColumn);
                    var del = hosts.Where(h => !keepSites.Contains(SiteOf(h.Key))).Select(h => h.Key).ToList();
                    if (del.Count == 0)
                    {
                        try { Directory.Delete(backup, true); } catch { }
                        backup = null;
                        return 0;
                    }
                    db.Exec("BEGIN");
                    int n;
                    try
                    {
                        n = db.ExecMany("DELETE FROM " + p.CookieTable + " WHERE " + p.HostColumn + " = ?1", del);
                        db.Exec("COMMIT");
                    }
                    catch { try { db.Exec("ROLLBACK"); } catch { } throw; }
                    return n;
                }
            }
            catch (Exception ex)
            {
                error = BrowserProfiles.IsRunning(p) ? Fmt.J(p.BrowserName, "이", "가") + " 열려 있어요" : ex.Message;
                return 0;
            }
        }

        public static string BackupRoot { get { return Path.Combine(AppPaths.DataDir, "backup", "cookies"); } }

        private static string Backup(BrowserProfile p, string file)
        {
            var dir = Path.Combine(BackupRoot, p.Browser + "-" + Safe(p.DirName) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(dir);
            foreach (var f in new[] { file, file + "-journal", file + "-wal", file + "-shm" })
                if (File.Exists(f)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
            File.WriteAllText(Path.Combine(dir, "target.txt"), file);
            // 오래된 백업은 프로필마다 최근 3개만 남김
            try
            {
                var prefix = p.Browser + "-" + Safe(p.DirName) + "-";
                foreach (var old in Directory.EnumerateDirectories(BackupRoot, prefix + "*").OrderByDescending(x => x).Skip(3)) Directory.Delete(old, true);
            }
            catch { }
            return dir;
        }

        private static string Safe(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }

        /// <summary>백업해 둔 쿠키 파일로 되돌림 (브라우저를 닫아야 함)</summary>
        public static string Restore(string backupDir)
        {
            try
            {
                var target = File.ReadAllText(Path.Combine(backupDir, "target.txt")).Trim();
                var proc = BrowserProcessOf(target);
                if (proc != null)
                {
                    var ps = System.Diagnostics.Process.GetProcessesByName(proc);
                    bool open = ps.Length > 0;
                    foreach (var x in ps) x.Dispose();
                    if (open) return "브라우저가 열려 있어요. 닫은 뒤 다시 해 주세요";
                }
                foreach (var ext in new[] { "-journal", "-wal", "-shm" })
                    if (File.Exists(target + ext) && !File.Exists(Path.Combine(backupDir, Path.GetFileName(target) + ext))) File.Delete(target + ext);
                foreach (var f in Directory.GetFiles(backupDir))
                {
                    if (Path.GetFileName(f) == "target.txt") continue;
                    File.Copy(f, Path.Combine(Path.GetDirectoryName(target), Path.GetFileName(f)), true);
                }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        private static string BrowserProcessOf(string path)
        {
            var p = path.ToLowerInvariant();
            if (p.Contains(@"\google\chrome\")) return "chrome";
            if (p.Contains(@"\microsoft\edge\")) return "msedge";
            if (p.Contains(@"\naver whale\")) return "whale";
            if (p.Contains(@"\brave-browser\")) return "brave";
            if (p.Contains(@"\firefox\")) return "firefox";
            return null;
        }
    }
}
