using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace FeatherClean.Core
{
    public enum UndoKind { None, StartupOn, TaskOn, ServiceStart, StoreTaskOn, MenuOn, CookieRestore }

    public sealed class HistoryEntry
    {
        public DateTime Time;
        public string Kind = "";     // 청소 · 프로그램 삭제 · 끄기 · 켜기 · 중복 파일 · 복원 지점 …
        public string Title = "";
        public string Detail = "";
        public long Freed;
        public UndoKind Undo;
        public string UndoData = ""; // 시작 항목 키 등
        public bool Undone;
        public bool ToRecycle;       // 휴지통에서 되살릴 수 있음
    }

    /// <summary>정리 기록 — 무엇을 했는지 남기고, 되돌릴 수 있는 것은 되돌림</summary>
    public static class History
    {
        private static readonly object Gate = new object();
        private static List<HistoryEntry> _items;
        private static string FilePath { get { return Path.Combine(AppPaths.DataDir, "history.tsv"); } }

        public static List<HistoryEntry> Items
        {
            get
            {
                lock (Gate)
                {
                    if (_items == null) Load();
                    return _items.OrderByDescending(x => x.Time).ToList();
                }
            }
        }

        public static void Add(HistoryEntry e)
        {
            lock (Gate)
            {
                if (_items == null) Load();
                if (e.Time == DateTime.MinValue) e.Time = DateTime.Now;
                _items.Add(e);
                if (_items.Count > 2000) _items.RemoveRange(0, _items.Count - 2000);
                Save();
            }
        }

        public static void MarkUndone(HistoryEntry e)
        {
            lock (Gate) { e.Undone = true; Save(); }
        }

        public static long TotalFreed { get { lock (Gate) { if (_items == null) Load(); return _items.Sum(x => x.Freed); } } }

        private static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n"); }

        private static string Unesc(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 't' ? '\t' : n == 'n' ? '\n' : n);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private static void Load()
        {
            _items = new List<HistoryEntry>();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    var p = line.Split('\t');
                    if (p.Length < 9) continue;
                    long freed; long.TryParse(p[4], out freed);
                    UndoKind uk; Enum.TryParse(p[5], out uk);
                    _items.Add(new HistoryEntry
                    {
                        Time = DateTime.ParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                        Kind = Unesc(p[1]), Title = Unesc(p[2]), Detail = Unesc(p[3]), Freed = freed, Undo = uk,
                        UndoData = Unesc(p[6]), Undone = p[7] == "1", ToRecycle = p[8] == "1",
                    });
                }
            }
            catch (Exception ex) { Log.Write("기록 읽기 실패: " + ex.Message); }
        }

        private static void Save()
        {
            try
            {
                var lines = _items.Select(e => string.Join("\t", new[]
                {
                    e.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), Esc(e.Kind), Esc(e.Title), Esc(e.Detail),
                    e.Freed.ToString(CultureInfo.InvariantCulture), e.Undo.ToString(), Esc(e.UndoData), e.Undone ? "1" : "0", e.ToRecycle ? "1" : "0",
                }));
                File.WriteAllLines(FilePath, lines, Encoding.UTF8);
            }
            catch (Exception ex) { Log.Write("기록 저장 실패: " + ex.Message); }
        }
    }

    /// <summary>설정 (key=value 한 줄씩)</summary>
    public static class Settings
    {
        private static Dictionary<string, string> _v;
        private static readonly object Gate = new object();
        private static string FilePath { get { return Path.Combine(AppPaths.DataDir, "settings.ini"); } }

        private static Dictionary<string, string> V
        {
            get
            {
                if (_v != null) return _v;
                _v = new Dictionary<string, string>();
                try
                {
                    if (File.Exists(FilePath))
                        foreach (var l in File.ReadAllLines(FilePath, Encoding.UTF8))
                        {
                            int eq = l.IndexOf('=');
                            if (eq > 0) _v[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
                        }
                }
                catch { }
                return _v;
            }
        }

        public static string Get(string k, string def) { lock (Gate) { string v; return V.TryGetValue(k, out v) ? v : def; } }
        public static bool Bool(string k, bool def) { var v = Get(k, def ? "1" : "0"); return v == "1" || v == "true"; }

        public static void Set(string k, string v)
        {
            lock (Gate)
            {
                V[k] = v;
                try { File.WriteAllLines(FilePath, V.Select(kv => kv.Key + "=" + kv.Value).ToList(), Encoding.UTF8); } catch { }
            }
        }

        /// <summary>깃털클리너가 '수동'으로 바꾼 서비스 — 다음 검사 때도 '꺼 둔 것'으로 보여 주고 다시 켤 수 있게</summary>
        public static HashSet<string> ServicesTurnedOff
        {
            get { return new HashSet<string>(Get("servicesOff", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase); }
        }

        public static void MarkServiceOff(string name, bool off)
        {
            lock (Gate)
            {
                var set = ServicesTurnedOff;
                if (off) set.Add(name); else set.Remove(name);
                Set("servicesOff", string.Join("|", set));
            }
        }

        public static void Set(string k, bool v) { Set(k, v ? "1" : "0"); }

        /// <summary>테마: auto · light · dark</summary>
        public static string Theme { get { return Get("theme", "auto"); } set { Set("theme", value); } }
        public static bool QuietUninstall { get { return Bool("quietUninstall", true); } set { Set("quietUninstall", value); } }
        public static bool RestorePointFirst { get { return Bool("restorePoint", true); } set { Set("restorePoint", value); } }
        public static bool GroupStartup { get { return Bool("groupStartup", false); } set { Set("groupStartup", value); } }
        public static bool SandboxCerts { get { return Bool("sandboxCerts", true); } set { Set("sandboxCerts", value); } }
    }

    /// <summary>시스템 복원 지점 (관리자 필요, 윈도는 24시간에 한 번만 새로 만듦)</summary>
    public static class RestorePoint
    {
        public static string Create(string description)
        {
            if (!Env.IsAdmin) return "관리자 권한이 필요해요";
            try
            {
                using (var mc = new System.Management.ManagementClass(@"\\.\root\default", "SystemRestore", null))
                {
                    var p = mc.GetMethodParameters("CreateRestorePoint");
                    p["Description"] = description;
                    p["RestorePointType"] = 12; // MODIFY_SETTINGS
                    p["EventType"] = 100;       // BEGIN_SYSTEM_CHANGE
                    var r = mc.InvokeMethod("CreateRestorePoint", p, null);
                    var code = r == null ? 0u : Convert.ToUInt32(r["ReturnValue"]);
                    if (code == 0) return null;
                    if (code == 1058) return "시스템 보호가 꺼져 있어요. 윈도우의 '복원 지점 만들기' 설정에서 먼저 켜 주세요.";
                    return "만들지 못함 (코드 " + code + ")";
                }
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
