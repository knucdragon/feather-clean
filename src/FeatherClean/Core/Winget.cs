using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace FeatherClean.Core
{
    public sealed class AppUpdate
    {
        public string Name = "";
        public string Id = "";
        public string Current = "";
        public string Available = "";
        public string Source = "";
        public bool Truncated;              // 글자 수가 넘쳐 ID가 잘림 — 자동 업데이트 불가
        public InstalledApp App;            // 설치 목록에서 찾은 같은 프로그램 (아이콘·설명)
        public bool CanUpgrade { get { return !Truncated && Id.Length > 0; } }
    }

    public sealed class UpdateReport
    {
        public List<AppUpdate> Items = new List<AppUpdate>();
        public string Error;                // 확인하지 못한 이유
        public bool NoWinget;               // 앱 설치 관리자(winget)가 없음
        public DateTime Checked = DateTime.Now;
    }

    /// <summary>
    /// 프로그램 업데이트 — 윈도우 기본 도구 winget(앱 설치 관리자)으로 새 버전을 확인하고 설치.
    /// winget 표는 언어에 따라 머리글이 바뀌므로 오른쪽 끝(원본·새 버전·현재 버전·ID)부터 읽음
    /// </summary>
    public static class Winget
    {
        public static string ExePath
        {
            get
            {
                var alias = System.IO.Path.Combine(AppPaths.Local, @"Microsoft\WindowsApps\winget.exe");
                return File.Exists(alias) ? alias : null;
            }
        }

        public static UpdateReport Check(IList<InstalledApp> apps, CancellationToken ct)
        {
            var r = new UpdateReport();
            var exe = ExePath;
            if (exe == null) { r.NoWinget = true; return r; }
            int code;
            string output;
            if (!Run(exe, "upgrade --accept-source-agreements --disable-interactivity", 120000, ct, null, out code, out output))
            {
                r.Error = "winget이 2분 안에 답하지 않았어요. 인터넷 연결을 확인해 주세요.";
                return r;
            }
            if (code == InvalidArgs) Run(exe, "upgrade --accept-source-agreements", 120000, ct, null, out code, out output);
            r.Items = Parse(output);
            if (r.Items.Count == 0 && code != 0 && code != NoUpdates)
            {
                var last = LastLine(output);
                r.Error = "확인하지 못했어요" + (string.IsNullOrEmpty(last) ? " (" + Hex(code) + ")" : " — " + last);
            }
            if (apps != null)
                foreach (var u in r.Items) u.App = Match(u, apps);
            return r;
        }

        private const int InvalidArgs = unchecked((int)0x8A150002);   // 모르는 옵션 (예전 판 winget)
        private const int NoUpdates = unchecked((int)0x8A150043);     // 업데이트 없음 (판에 따라 쓰임)

        private static readonly Regex Ansi = new Regex(@"\x1B\[[0-9;?]*[A-Za-z]");
        private static readonly Regex IdRx = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._+\-]*…?$");

        public static List<AppUpdate> Parse(string output)
        {
            var list = new List<AppUpdate>();
            if (string.IsNullOrEmpty(output)) return list;
            var lines = Clean(output);
            bool inTable = false;
            foreach (var line in lines)
            {
                var t = line.Trim();
                if (t.Length >= 10 && t.All(c => c == '-' || c == '─')) { inTable = true; continue; }
                if (!inTable || t.Length == 0) continue;
                var tok = Regex.Split(t, @"\s+");
                if (tok.Length < 4) continue;
                int n = tok.Length;
                string src = "";
                if (tok[n - 1] == "winget" || tok[n - 1] == "msstore") { src = tok[n - 1]; n--; }
                if (n < 3) continue;
                var avail = tok[n - 1];
                var cur = tok[n - 2];
                int idAt = n - 3;
                if (idAt >= 1 && (tok[idAt] == "<" || tok[idAt] == ">")) { cur = tok[idAt] + " " + cur; idAt--; }
                if (idAt < 0) continue;
                var id = tok[idAt];
                if (!IdRx.IsMatch(id) || !Regex.IsMatch(avail, @"\d")) continue;
                var name = string.Join(" ", tok.Take(idAt));
                if (name.Length == 0) name = id;
                list.Add(new AppUpdate { Name = name.TrimEnd('…'), Id = id, Current = cur, Available = avail, Source = src, Truncated = id.EndsWith("…") });
            }
            return list;
        }

        /// <summary>진행 표시(\r 뒤로 덮어쓰기)·색 코드를 걷어 낸 줄 목록</summary>
        private static List<string> Clean(string output)
        {
            var res = new List<string>();
            foreach (var raw in output.Replace("\r\n", "\n").Split('\n'))
            {
                var s = raw;
                int cr = s.LastIndexOf('\r');
                if (cr >= 0) s = s.Substring(cr + 1);
                s = Ansi.Replace(s, "");
                s = new string(s.Where(c => c >= ' ' || c == '\t').ToArray());
                res.Add(s);
            }
            return res;
        }

        private static string LastLine(string output)
        {
            return Clean(output ?? "").Select(x => x.Trim()).LastOrDefault(x => x.Length > 3 && !x.All(c => "-\\|/ ".IndexOf(c) >= 0));
        }

        public static string Hex(int code) { return "0x" + code.ToString("X8"); }

        private static InstalledApp Match(AppUpdate u, IList<InstalledApp> apps)
        {
            var n = u.Name.ToLowerInvariant();
            if (n.Length < 2) return null;
            return apps.FirstOrDefault(a => a.Name.Equals(u.Name, StringComparison.OrdinalIgnoreCase))
                ?? apps.FirstOrDefault(a => a.Name.Length >= 3 && (a.Name.ToLowerInvariant().StartsWith(n) || n.StartsWith(a.Name.ToLowerInvariant())));
        }

        /// <summary>한 프로그램 업데이트. 성공이면 null, 아니면 이유</summary>
        public static string Upgrade(AppUpdate u, CancellationToken ct, Action<string> progress)
        {
            var exe = ExePath;
            if (exe == null) return "winget이 없어요";
            if (!u.CanUpgrade) return "ID가 잘려 있어 자동으로 업데이트할 수 없어요";
            var args = "upgrade --id " + Quote(u.Id) + " --exact" + (u.Source.Length > 0 ? " --source " + u.Source : "") +
                       " --silent --accept-package-agreements --accept-source-agreements";
            int code;
            string output;
            if (!Run(exe, args + " --disable-interactivity", 15 * 60 * 1000, ct, progress, out code, out output))
                return ct.IsCancellationRequested ? "건너뜀" : "15분 안에 끝나지 않았어요";
            if (code == InvalidArgs && !Run(exe, args, 15 * 60 * 1000, ct, progress, out code, out output)) return "건너뜀";
            if (code == 0) return null;
            var last = LastLine(output);
            return "실패" + (string.IsNullOrEmpty(last) ? " (" + Hex(code) + ")" : " — " + last);
        }

        private static string Quote(string s) { return s.IndexOf(' ') >= 0 ? "\"" + s + "\"" : s; }

        /// <summary>창 없이 실행하고 출력을 모음. 시간 안에 끝나면 true</summary>
        private static bool Run(string exe, string args, int timeoutMs, CancellationToken ct, Action<string> progress, out int code, out string output)
        {
            code = -1;
            var sb = new StringBuilder();
            output = "";
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            using (var p = new Process { StartInfo = psi })
            {
                p.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null) return;
                    lock (sb) sb.AppendLine(e.Data);
                    if (progress != null)
                    {
                        var l = Clean(e.Data).Select(x => x.Trim()).LastOrDefault(x => x.Length > 3);
                        if (l != null && !l.All(c => "-\\|/ █▒".IndexOf(c) >= 0)) progress(l);
                    }
                };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                var until = DateTime.Now.AddMilliseconds(timeoutMs);
                while (!p.WaitForExit(300))
                {
                    if (ct.IsCancellationRequested || DateTime.Now > until)
                    {
                        try { p.Kill(); } catch { }
                        lock (sb) output = sb.ToString();
                        return false;
                    }
                }
                p.WaitForExit();
                code = p.ExitCode;
            }
            lock (sb) output = sb.ToString();
            return true;
        }
    }
}
