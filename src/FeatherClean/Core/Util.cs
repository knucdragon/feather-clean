using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace FeatherClean.Core
{
    /// <summary>숫자·크기·날짜를 짧은 한국어로</summary>
    public static class Fmt
    {
        public static string Size(long bytes)
        {
            if (bytes < 0) bytes = 0;
            if (bytes < 1024) return bytes + "B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return kb.ToString(kb < 10 ? "0.#" : "0") + "KB";
            double mb = kb / 1024.0;
            if (mb < 1024) return mb.ToString(mb < 10 ? "0.#" : "0") + "MB";
            double gb = mb / 1024.0;
            if (gb < 1024) return gb.ToString(gb < 100 ? "0.##" : "0.#") + "GB";
            return (gb / 1024.0).ToString("0.##") + "TB";
        }

        public static string Count(int n) { return n.ToString("N0"); }
        public static string Count(long n) { return n.ToString("N0"); }

        /// <summary>받침에 따라 조사를 고름 — J("크롬", "이", "가") → "크롬이", J("엣지", "이", "가") → "엣지가"</summary>
        public static string J(string word, string withFinal, string withoutFinal)
        {
            if (string.IsNullOrEmpty(word)) return word;
            char c = word[word.Length - 1];
            bool final;
            if (c >= 0xAC00 && c <= 0xD7A3) final = (c - 0xAC00) % 28 != 0;
            else final = "013678LMNlmn".IndexOf(c) >= 0; // 숫자·영문은 읽는 소리 기준으로 대강
            return word + (final ? withFinal : withoutFinal);
        }

        public static string Ago(DateTime t)
        {
            if (t == DateTime.MinValue) return "";
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "방금";
            if (d.TotalHours < 1) return (int)d.TotalMinutes + "분 전";
            if (d.TotalDays < 1) return (int)d.TotalHours + "시간 전";
            if (d.TotalDays < 60) return (int)d.TotalDays + "일 전";
            if (d.TotalDays < 730) return (int)(d.TotalDays / 30) + "개월 전";
            return (int)(d.TotalDays / 365) + "년 전";
        }

        public static string Date(DateTime t) { return t == DateTime.MinValue ? "" : t.ToString("yyyy.MM.dd"); }

        public static string Duration(TimeSpan t)
        {
            if (t.TotalDays >= 1) return (int)t.TotalDays + "일 " + t.Hours + "시간";
            if (t.TotalHours >= 1) return (int)t.TotalHours + "시간 " + t.Minutes + "분";
            return Math.Max(1, (int)t.TotalMinutes) + "분";
        }

        public static string Percent(double v) { return (v * 100).ToString(v < 0.1 ? "0.#" : "0") + "%"; }

        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }

    /// <summary>진단 기록 (%LOCALAPPDATA%\FeatherClean\log.txt) — 문제 생겼을 때 확인용</summary>
    public static class Log
    {
        private static readonly object Gate = new object();
        public static string Path;

        public static void Write(string msg)
        {
            try
            {
                lock (Gate)
                {
                    if (Path == null) Path = System.IO.Path.Combine(AppPaths.DataDir, "log.txt");
                    var fi = new FileInfo(Path);
                    if (fi.Exists && fi.Length > 2 * 1024 * 1024) fi.Delete();
                    File.AppendAllText(Path, DateTime.Now.ToString("MM-dd HH:mm:ss ") + msg + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    public static class AppPaths
    {
        private static string _data;

        /// <summary>설정·기록을 두는 곳 (시험 때는 환경 변수로 바꿈)</summary>
        public static string DataDir
        {
            get
            {
                if (_data == null)
                {
                    var env = Environment.GetEnvironmentVariable("FEATHER_CLEAN_DATA");
                    _data = string.IsNullOrEmpty(env)
                        ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FeatherClean")
                        : env;
                    try { Directory.CreateDirectory(_data); } catch { }
                }
                return _data;
            }
            set { _data = value; try { Directory.CreateDirectory(_data); } catch { } }
        }

        public static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        public static string User { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        public static string ProgramData { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); } }
        public static string Windows { get { return Environment.GetFolderPath(Environment.SpecialFolder.Windows); } }

        public static string SystemRoot
        {
            get
            {
                var w = Windows;
                return string.IsNullOrEmpty(w) ? "C:\\" : System.IO.Path.GetPathRoot(w);
            }
        }

        public static string ProgramFiles
        {
            get
            {
                var p = Environment.GetEnvironmentVariable("ProgramW6432");
                return string.IsNullOrEmpty(p) ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) : p;
            }
        }

        public static string ProgramFilesX86 { get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86); } }

        private static readonly Guid DownloadsId = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        public static string Downloads
        {
            get
            {
                try
                {
                    IntPtr p;
                    if (Native.SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out p) == 0)
                    {
                        var s = Marshal.PtrToStringUni(p);
                        Marshal.FreeCoTaskMem(p);
                        if (!string.IsNullOrEmpty(s)) return s;
                    }
                }
                catch { }
                return System.IO.Path.Combine(User, "Downloads");
            }
        }

        public static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        public static string Documents { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } }
        public static string Pictures { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); } }
        public static string Videos { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyVideos); } }
        public static string Music { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyMusic); } }

        /// <summary>%변수%를 풀고 따옴표를 벗긴 경로</summary>
        public static string Expand(string p)
        {
            if (string.IsNullOrEmpty(p)) return p;
            p = Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'));
            return p;
        }

        public static bool IsUnder(string path, string folder)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(folder)) return false;
            var f = folder.TrimEnd('\\') + "\\";
            return path.StartsWith(f, StringComparison.OrdinalIgnoreCase) || string.Equals(path.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class Env
    {
        private static bool? _admin;

        public static bool IsWindows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        public static bool IsAdmin
        {
            get
            {
                if (_admin == null)
                {
                    try { _admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
                    catch { _admin = false; }
                }
                return _admin.Value;
            }
        }

        public static string ExePath
        {
            get
            {
                try { return Process.GetCurrentProcess().MainModule.FileName; }
                catch { return System.Reflection.Assembly.GetEntryAssembly().Location; }
            }
        }

        /// <summary>관리자 권한으로 다시 실행 (사용자가 승인 창에서 거절하면 false)</summary>
        public static bool RelaunchAsAdmin(string args)
        {
            try
            {
                var psi = new ProcessStartInfo(ExePath, args ?? "") { UseShellExecute = true, Verb = "runas" };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("관리자 재실행 실패: " + ex.Message);
                return false;
            }
        }
    }

    /// <summary>탐색기·웹·설정 열기</summary>
    public static class Shell
    {
        public static void Open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Write("열기 실패 " + target + ": " + ex.Message); }
        }

        public static void ShowInExplorer(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
                else
                {
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            }
            catch (Exception ex) { Log.Write("탐색기 열기 실패: " + ex.Message); }
        }

        public static void WebSearch(string query)
        {
            Open("https://www.google.com/search?q=" + Uri.EscapeDataString(query));
        }
    }

    /// <summary>파일 지우기 — 개인 파일은 휴지통, 캐시는 바로 삭제</summary>
    public static class Files
    {
        /// <summary>휴지통으로 보냄. 휴지통에 못 들어가는 크기면 윈도가 영구 삭제 전에 한 번 물어봄</summary>
        public static bool ToRecycleBin(IList<string> paths)
        {
            if (paths == null || paths.Count == 0) return true;
            try
            {
                var sb = new StringBuilder();
                foreach (var p in paths) { sb.Append(p); sb.Append('\0'); }
                sb.Append('\0');
                var op = new Native.SHFILEOPSTRUCT
                {
                    wFunc = Native.FO_DELETE,
                    pFrom = sb.ToString(),
                    fFlags = (ushort)(Native.FOF_ALLOWUNDO | Native.FOF_NOCONFIRMATION | Native.FOF_SILENT | Native.FOF_NOERRORUI | Native.FOF_WANTNUKEWARNING),
                };
                int r = Native.SHFileOperation(ref op);
                if (r != 0) Log.Write("휴지통 이동 코드 " + r);
                return r == 0 && !op.fAnyOperationsAborted;
            }
            catch (Exception ex)
            {
                Log.Write("휴지통 이동 실패: " + ex.Message);
                return false;
            }
        }

        /// <summary>폴더 안을 비움 (폴더 자체는 남김). 사용 중인 파일은 건너뜀. 지운 크기를 돌려줌</summary>
        public static long DeleteContents(string dir, TimeSpan? olderThan, ref int skipped)
        {
            long freed = 0;
            if (!Directory.Exists(dir)) return 0;
            var cutoff = olderThan.HasValue ? DateTime.Now - olderThan.Value : DateTime.MaxValue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(dir); } catch { skipped++; return 0; }
            foreach (var f in files)
            {
                try
                {
                    var fi = new FileInfo(f);
                    if (olderThan.HasValue && fi.LastWriteTime > cutoff) continue;
                    long len = fi.Length;
                    if ((fi.Attributes & FileAttributes.ReadOnly) != 0) fi.Attributes &= ~FileAttributes.ReadOnly;
                    fi.Delete();
                    freed += len;
                }
                catch { skipped++; }
            }
            IEnumerable<string> dirs;
            try { dirs = Directory.EnumerateDirectories(dir); } catch { skipped++; return freed; }
            foreach (var d in dirs)
            {
                try
                {
                    var di = new DirectoryInfo(d);
                    if ((di.Attributes & FileAttributes.ReparsePoint) != 0) { di.Delete(); continue; } // 연결만 끊음 (안쪽은 그대로)
                    freed += DeleteContents(d, olderThan, ref skipped);
                    if (!Directory.EnumerateFileSystemEntries(d).Any()) di.Delete();
                }
                catch { skipped++; }
            }
            return freed;
        }

        /// <summary>폴더 크기 (연결 폴더는 따라가지 않음)</summary>
        public static long DirSize(string dir, TimeSpan? olderThan, ref int count)
        {
            long total = 0;
            var cutoff = olderThan.HasValue ? DateTime.Now - olderThan.Value : DateTime.MaxValue;
            var stack = new Stack<string>();
            stack.Push(dir);
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                Native.WIN32_FIND_DATA fd;
                var h = Native.FindFirstFileEx(Path.Combine(d, "*"), Native.FindExInfoBasic, out fd, 0, IntPtr.Zero, Native.FIND_FIRST_EX_LARGE_FETCH);
                if (h == Native.INVALID_HANDLE_VALUE) continue;
                try
                {
                    do
                    {
                        var name = fd.cFileName;
                        if (name == "." || name == "..") continue;
                        if ((fd.dwFileAttributes & (uint)FileAttributes.Directory) != 0)
                        {
                            if ((fd.dwFileAttributes & (uint)FileAttributes.ReparsePoint) == 0) stack.Push(Path.Combine(d, name));
                        }
                        else
                        {
                            if (olderThan.HasValue && Native.ToDate(fd.ftLastWriteTime) > cutoff) continue;
                            total += ((long)fd.nFileSizeHigh << 32) | fd.nFileSizeLow;
                            count++;
                        }
                    } while (Native.FindNextFile(h, out fd));
                }
                finally { Native.FindClose(h); }
            }
            return total;
        }
    }

    /// <summary>명령줄을 실행 파일과 인자로 나눔 ("C:\Program Files\X\a.exe" -x, 따옴표 없는 경로 포함)</summary>
    public static class CmdLine
    {
        public static void Split(string cmd, out string file, out string args)
        {
            file = ""; args = "";
            if (string.IsNullOrWhiteSpace(cmd)) return;
            cmd = cmd.Trim();
            if (cmd.StartsWith("\""))
            {
                int end = cmd.IndexOf('"', 1);
                if (end > 0)
                {
                    file = cmd.Substring(1, end - 1);
                    args = cmd.Substring(end + 1).Trim();
                    return;
                }
            }
            // 따옴표 없는 경로: .exe 까지를 파일로 봄
            int exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exe > 0)
            {
                file = cmd.Substring(0, exe + 4);
                args = cmd.Substring(exe + 4).Trim();
                return;
            }
            int sp = cmd.IndexOf(' ');
            if (sp > 0) { file = cmd.Substring(0, sp); args = cmd.Substring(sp + 1).Trim(); }
            else file = cmd;
        }

        /// <summary>명령줄에서 실행 파일 경로만 (rundll32 "x.dll,Entry" 같은 경우는 dll 쪽)</summary>
        public static string ExeOf(string cmd)
        {
            string file, args;
            Split(AppPaths.Expand(cmd ?? ""), out file, out args);
            if (string.IsNullOrEmpty(file)) return "";
            var name = Path.GetFileName(file).ToLowerInvariant();
            if ((name == "rundll32.exe" || name == "rundll32") && args.Length > 0)
            {
                var a = args.Trim().Trim('"');
                int comma = a.IndexOf(',');
                if (comma > 0) a = a.Substring(0, comma);
                return a.Trim('"');
            }
            if (!Path.IsPathRooted(file))
            {
                var sys = Path.Combine(Environment.SystemDirectory, file);
                if (File.Exists(sys)) return sys;
                if (File.Exists(sys + ".exe")) return sys + ".exe";
            }
            return file;
        }
    }

    /// <summary>실행 파일의 회사·설명</summary>
    public static class FileMeta
    {
        private static readonly Dictionary<string, FileVersionInfo> Cache = new Dictionary<string, FileVersionInfo>(StringComparer.OrdinalIgnoreCase);

        public static FileVersionInfo Info(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            lock (Cache)
            {
                FileVersionInfo hit;
                if (Cache.TryGetValue(path, out hit)) return hit;
                FileVersionInfo v = null;
                try { if (File.Exists(path)) v = FileVersionInfo.GetVersionInfo(path); } catch { }
                Cache[path] = v;
                return v;
            }
        }

        public static string Company(string path) { var v = Info(path); return v == null ? "" : (v.CompanyName ?? "").Trim(); }
        public static string Description(string path) { var v = Info(path); return v == null ? "" : (v.FileDescription ?? "").Trim(); }
        public static string Product(string path) { var v = Info(path); return v == null ? "" : (v.ProductName ?? "").Trim(); }

        public static bool IsMicrosoft(string path)
        {
            var c = Company(path);
            return c.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
