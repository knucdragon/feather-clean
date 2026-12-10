using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace FeatherClean.Core
{
    public sealed class BrowserExtension
    {
        public BrowserProfile Profile;
        public string Id = "";
        public string Name = "";
        public string Description = "";
        public string Version = "";
        public string Icon;                 // 아이콘 PNG 파일
        public bool Enabled = true;
        public bool FromStore = true;
        public bool ByPolicy;               // 회사(정책)가 설치 — 지울 수 없음
        public bool ByDefault;              // 브라우저나 PC 제조사가 기본으로 넣음
        public bool ChangesSearch;          // 검색 엔진·새 탭·시작 페이지를 바꿈
        public bool AllSites;               // 모든 사이트의 내용을 읽고 바꿀 수 있음
        public DateTime Installed = DateTime.MinValue;
        public DateTime LastActivity = DateTime.MinValue; // 확장이 자료를 마지막으로 저장한 때 (모르면 MinValue)

        public bool Stale { get { return LastActivity != DateTime.MinValue && (DateTime.Now - LastActivity).TotalDays > 180 && (DateTime.Now - Installed).TotalDays > 180; } }

        /// <summary>살펴볼 이유 — 위에서부터 중요한 순서</summary>
        public List<string> Reasons
        {
            get
            {
                var r = new List<string>();
                if (ByPolicy) return r;
                if (ChangesSearch) r.Add("검색 엔진·새 탭·시작 페이지를 바꿔요. 광고 확장이 자주 쓰는 방식이에요.");
                if (!FromStore && !ByDefault) r.Add("공식 확장 스토어가 아닌 곳에서 설치됐어요.");
                if (!Enabled) r.Add("꺼 둔 채로 남아 있어요. 쓰지 않으면 지워도 돼요.");
                if (Stale) r.Add("6개월 넘게 쓴 흔적이 없어요.");
                return r;
            }
        }

        /// <summary>0 광고형 의심, 1 살펴볼 것, 2 괜찮음, 3 회사·기본</summary>
        public int Level
        {
            get
            {
                if (ByPolicy || (ByDefault && !ChangesSearch)) return 3;
                if (ChangesSearch || (!FromStore && !ByDefault)) return 0;
                return Reasons.Count > 0 ? 1 : 2;
            }
        }
    }

    /// <summary>
    /// 브라우저 확장 프로그램 읽기 — 크롬 계열은 프로필의 Extensions 폴더 + Preferences, 파이어폭스는 extensions.json.
    /// 지우기는 브라우저가 해야 안전함 (직접 지우면 브라우저가 '손상됨'으로 보고 다시 설치하기도 함) → 브라우저의 확장 화면을 열어 줌
    /// </summary>
    public static class ExtensionScanner
    {
        public static List<BrowserExtension> Scan(List<BrowserProfile> profiles)
        {
            var list = new List<BrowserExtension>();
            foreach (var p in profiles)
            {
                try { list.AddRange(p.Firefox ? Firefox(p) : Chromium(p)); }
                catch (Exception ex) { Log.Write("확장 읽기 실패 " + p.Label + ": " + ex.Message); }
            }
            return list;
        }

        // Chrome extensions::Manifest::Location — 5 COMPONENT, 10 EXTERNAL_COMPONENT은 브라우저 안 기능
        private static readonly int[] Component = { 5, 10 };
        private static readonly int[] Policy = { 7, 9 };

        private static List<BrowserExtension> Chromium(BrowserProfile p)
        {
            var list = new List<BrowserExtension>();
            var extDir = Path.Combine(p.Dir, "Extensions");
            if (!Directory.Exists(extDir)) return list;
            var settings = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pf in new[] { "Preferences", "Secure Preferences" })
            {
                try
                {
                    var f = Path.Combine(p.Dir, pf);
                    if (!File.Exists(f)) continue;
                    var d = MiniJson.Get(MiniJson.Object(File.ReadAllText(f)), "extensions.settings") as Dictionary<string, object>;
                    if (d == null) continue;
                    foreach (var kv in d)
                    {
                        object prev;
                        if (settings.TryGetValue(kv.Key, out prev) && prev is Dictionary<string, object> && kv.Value is Dictionary<string, object>)
                            foreach (var x in (Dictionary<string, object>)kv.Value) ((Dictionary<string, object>)prev)[x.Key] = x.Value;
                        else settings[kv.Key] = kv.Value;
                    }
                }
                catch (Exception ex) { Log.Write(pf + " 읽기 실패: " + ex.Message); }
            }
            foreach (var idDir in Directory.EnumerateDirectories(extDir))
            {
                var id = Path.GetFileName(idDir);
                if (id == "Temp" || id.Length != 32) continue;
                var verDir = Directory.EnumerateDirectories(idDir).OrderByDescending(d => d, StringComparer.Ordinal).FirstOrDefault(d => File.Exists(Path.Combine(d, "manifest.json")));
                if (verDir == null) continue;
                Dictionary<string, object> man;
                try { man = MiniJson.Object(File.ReadAllText(Path.Combine(verDir, "manifest.json"))); } catch { continue; }
                if (man == null) continue;
                object st;
                settings.TryGetValue(id, out st);
                if (st == null && settings.Count > 0) continue; // 브라우저 목록에 없는 폴더 (지운 뒤 다음 실행 때 치워질 것)
                var loc = (int)(MiniJson.Num(st, "location") ?? 1);
                if (Component.Contains(loc)) continue;
                if (MiniJson.Get(man, "theme") != null) continue; // 테마는 확장이 아님
                var e = new BrowserExtension
                {
                    Profile = p,
                    Id = id,
                    Version = MiniJson.Str(man, "version") ?? Path.GetFileName(verDir),
                    ByPolicy = Policy.Contains(loc),
                    ByDefault = MiniJson.Bool(st, "was_installed_by_default") == true || MiniJson.Bool(st, "was_installed_by_oem") == true,
                };
                e.Name = Localize(verDir, man, MiniJson.Str(man, "name")) ?? id;
                e.Description = Localize(verDir, man, MiniJson.Str(man, "description")) ?? "";
                var fromStore = MiniJson.Bool(st, "from_webstore");
                e.FromStore = fromStore ?? (loc == 1);
                if (!e.FromStore)
                {
                    // 엣지 추가 기능 스토어·웨일 스토어에서 받은 것도 '스토어'로 봄 (업데이트 주소 기준)
                    var upd = MiniJson.Str(man, "update_url") ?? "";
                    if (Regex.IsMatch(upd, @"edge\.microsoft\.com|clients2\.google\.com|store\.whale\.naver\.com|whale\.naver\.com", RegexOptions.IgnoreCase)) e.FromStore = true;
                }
                // 켜짐 여부: 예전 판은 state(1 켜짐), 새 판은 disable_reasons(비어 있으면 켜짐)
                var state = MiniJson.Num(st, "state");
                var dr = MiniJson.Get(st, "disable_reasons");
                bool disabledByReason = (dr is double && (double)dr != 0) || (dr is List<object> && ((List<object>)dr).Count > 0);
                e.Enabled = !(disabledByReason || (state.HasValue && state.Value == 0 && dr == null));
                e.ChangesSearch = MiniJson.Get(man, "chrome_settings_overrides") != null || MiniJson.Get(man, "chrome_url_overrides.newtab") != null;
                e.AllSites = HasAllSites(man);
                e.Installed = ChromeTime(MiniJson.Str(st, "first_install_time") ?? MiniJson.Str(st, "install_time"));
                if (e.Installed == DateTime.MinValue) try { e.Installed = Directory.GetCreationTime(verDir); } catch { }
                e.LastActivity = LastWrite(new[]
                {
                    Path.Combine(p.Dir, "Local Extension Settings", id), Path.Combine(p.Dir, "Sync Extension Settings", id),
                    Path.Combine(p.Dir, "IndexedDB", "chrome-extension_" + id + "_0.indexeddb.leveldb"), Path.Combine(p.Dir, "Storage", "ext", id),
                });
                e.Icon = IconOf(verDir, man);
                list.Add(e);
            }
            return list;
        }

        private static bool HasAllSites(Dictionary<string, object> man)
        {
            var pats = new List<string>();
            foreach (var key in new[] { "permissions", "host_permissions", "optional_host_permissions" })
            {
                var l = MiniJson.Get(man, key) as List<object>;
                if (l != null) pats.AddRange(l.OfType<string>());
            }
            var cs = MiniJson.Get(man, "content_scripts") as List<object>;
            if (cs != null)
                foreach (var c in cs.OfType<Dictionary<string, object>>())
                {
                    var m = MiniJson.Get(c, "matches") as List<object>;
                    if (m != null) pats.AddRange(m.OfType<string>());
                }
            return pats.Any(x => x == "<all_urls>" || x == "*://*/*" || x == "http://*/*" || x == "https://*/*");
        }

        /// <summary>__MSG_appName__ 같은 이름을 _locales에서 찾아 바꿈 (한국어 → 기본 언어 → 영어)</summary>
        private static string Localize(string dir, Dictionary<string, object> man, string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var m = Regex.Match(text, @"^__MSG_(\w+)__$");
            if (!m.Success) return text;
            var key = m.Groups[1].Value;
            foreach (var lang in new[] { "ko", MiniJson.Str(man, "default_locale"), "en", "en_US" }.Where(x => !string.IsNullOrEmpty(x)).Distinct())
            {
                try
                {
                    var f = Path.Combine(dir, "_locales", lang, "messages.json");
                    if (!File.Exists(f)) continue;
                    var msgs = MiniJson.Object(File.ReadAllText(f));
                    if (msgs == null) continue;
                    var hit = msgs.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
                    var v = hit == null ? null : MiniJson.Str(msgs[hit], "message");
                    if (!string.IsNullOrEmpty(v)) return v;
                }
                catch { }
            }
            return null;
        }

        private static string IconOf(string dir, Dictionary<string, object> man)
        {
            var icons = MiniJson.Get(man, "icons") as Dictionary<string, object>;
            if (icons == null) return null;
            int best = -1;
            string path = null;
            foreach (var kv in icons)
            {
                int size;
                if (!int.TryParse(kv.Key, out size) || !(kv.Value is string)) continue;
                // 32~64px에 가장 가까운 것
                int score = size >= 32 ? 1000 - Math.Abs(size - 48) : size;
                if (score > best) { best = score; path = (string)kv.Value; }
            }
            if (path == null) return null;
            var full = Path.Combine(dir, path.TrimStart('/').Replace('/', '\\'));
            return File.Exists(full) && full.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? full : null;
        }

        /// <summary>크롬 시간(1601년부터 마이크로초) → 날짜</summary>
        public static DateTime ChromeTime(string v)
        {
            long us;
            if (string.IsNullOrEmpty(v) || !long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out us) || us <= 0) return DateTime.MinValue;
            try { return DateTime.FromFileTimeUtc(us * 10).ToLocalTime(); } catch { return DateTime.MinValue; }
        }

        private static DateTime LastWrite(IEnumerable<string> paths)
        {
            var best = DateTime.MinValue;
            foreach (var p in paths)
            {
                try
                {
                    if (!Directory.Exists(p)) continue;
                    var t = Directory.GetLastWriteTime(p);
                    foreach (var f in Directory.EnumerateFiles(p)) { var ft = File.GetLastWriteTime(f); if (ft > t) t = ft; }
                    if (t > best) best = t;
                }
                catch { }
            }
            return best;
        }

        private static List<BrowserExtension> Firefox(BrowserProfile p)
        {
            var list = new List<BrowserExtension>();
            var f = Path.Combine(p.Dir, "extensions.json");
            if (!File.Exists(f)) return list;
            var root = MiniJson.Object(File.ReadAllText(f));
            var addons = MiniJson.Get(root, "addons") as List<object>;
            if (addons == null) return list;
            foreach (var a in addons.OfType<Dictionary<string, object>>())
            {
                if (MiniJson.Str(a, "type") != "extension") continue;
                var loc = MiniJson.Str(a, "location") ?? "";
                if (loc == "app-builtin" || loc == "app-system-defaults" || loc == "app-system-addons") continue;
                if (MiniJson.Bool(a, "hidden") == true) continue;
                var e = new BrowserExtension
                {
                    Profile = p,
                    Id = MiniJson.Str(a, "id") ?? "",
                    Name = MiniJson.Str(a, "defaultLocale.name") ?? MiniJson.Str(a, "id") ?? "",
                    Description = MiniJson.Str(a, "defaultLocale.description") ?? "",
                    Version = MiniJson.Str(a, "version") ?? "",
                    Enabled = MiniJson.Bool(a, "active") != false,
                    ByPolicy = loc == "app-system-share" || loc == "winreg-app-global" || loc == "winreg-app-user",
                };
                var src = MiniJson.Str(a, "sourceURI") ?? "";
                e.FromStore = src.Length == 0 || src.IndexOf("addons.mozilla.org", StringComparison.OrdinalIgnoreCase) >= 0 || src.IndexOf("mozilla.net", StringComparison.OrdinalIgnoreCase) >= 0;
                var inst = MiniJson.Num(a, "installDate");
                if (inst.HasValue) try { e.Installed = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(inst.Value).ToLocalTime(); } catch { }
                list.Add(e);
            }
            return list;
        }

        /// <summary>브라우저 실행 파일 — 프로필 옆 Application 폴더, Program Files 순서로 찾고 없으면 이름만 (윈도우가 App Paths에서 찾음)</summary>
        private static string FindExe(BrowserProfile p)
        {
            try
            {
                if (p.Firefox)
                {
                    foreach (var pf in new[] { AppPaths.ProgramFiles, AppPaths.ProgramFilesX86 })
                    {
                        var f = Path.Combine(pf ?? "", "Mozilla Firefox", "firefox.exe");
                        if (File.Exists(f)) return f;
                    }
                    return p.Exe;
                }
                var userData = Path.GetDirectoryName(p.Dir);                 // …\Chrome\User Data
                var product = Path.GetDirectoryName(userData);               // …\Google\Chrome
                var local = Path.Combine(product, "Application", p.Exe);
                if (File.Exists(local)) return local;
                var rel = product.Substring(AppPaths.Local.Length).TrimStart('\\');
                foreach (var pf in new[] { AppPaths.ProgramFiles, AppPaths.ProgramFilesX86 })
                {
                    var f = Path.Combine(pf ?? "", rel, "Application", p.Exe);
                    if (File.Exists(f)) return f;
                }
            }
            catch { }
            return p.Exe;
        }

        /// <summary>브라우저의 확장 화면을 엶 — 거기서 '삭제'를 누르면 브라우저가 깨끗하게 지움</summary>
        public static string OpenManager(BrowserExtension e)
        {
            try
            {
                var p = e.Profile;
                string url = p.Firefox ? "about:addons" : p.Scheme + "://extensions/?id=" + e.Id;
                string args = p.Firefox ? url : "--profile-directory=\"" + p.DirName + "\" \"" + url + "\"";
                var exe = FindExe(p);
                Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true });
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
