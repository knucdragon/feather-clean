using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace FeatherClean.Core
{
    public enum DupAdvice { Keep, Delete, Caution, Backup }

    public sealed class DupFile
    {
        public string Path;
        public long Size;
        public DateTime Created;
        public DateTime Modified;
        public DupAdvice Advice;
        public string Why = "";
        public bool Checked;
    }

    public sealed class DupGroup
    {
        public long Size;
        public List<DupFile> Files = new List<DupFile>();
        public long Waste { get { return Size * (Files.Count - 1); } }
        public string Kind; // 사진·영상·문서·압축·설치 파일·기타
    }

    /// <summary>
    /// 중복 파일 찾기 (지난번 '중복 파일 찾기' 방식)
    /// 1) 크기가 같은 파일만 → 2) 앞·뒤 32KB 비교 → 3) 64MB 이하는 전체, 큰 파일은 표본 16곳 비교 (xxHash64)
    /// 지우기 직전에는 남길 파일과 바이트 단위로 한 번 더 대조
    /// </summary>
    public static class DupFinder
    {
        public sealed class Options
        {
            public List<string> Roots = new List<string>();
            public long MinSize = 1024 * 1024;
            public List<string> Exclude = new List<string>();
        }

        private static string CachePath { get { return System.IO.Path.Combine(AppPaths.DataDir, "hashcache.tsv"); } }
        private static Dictionary<string, string> _cache;

        public static List<DupGroup> Find(Options o, Action<string> progress, CancellationToken ct)
        {
            LoadCache();
            // 1) 파일 목록
            var bySize = new Dictionary<long, List<DupFile>>();
            int listed = 0;
            foreach (var r in o.Roots.Where(Directory.Exists))
            {
                var stack = new Stack<string>();
                stack.Push(r);
                while (stack.Count > 0 && !ct.IsCancellationRequested)
                {
                    var d = stack.Pop();
                    if (o.Exclude.Any(x => AppPaths.IsUnder(d, x))) continue;
                    Native.WIN32_FIND_DATA fd;
                    var h = Native.FindFirstFileEx(System.IO.Path.Combine(d, "*"), Native.FindExInfoBasic, out fd, 0, IntPtr.Zero, Native.FIND_FIRST_EX_LARGE_FETCH);
                    if (h == Native.INVALID_HANDLE_VALUE) continue;
                    try
                    {
                        do
                        {
                            if (fd.cFileName == "." || fd.cFileName == "..") continue;
                            var full = System.IO.Path.Combine(d, fd.cFileName);
                            if ((fd.dwFileAttributes & (uint)FileAttributes.Directory) != 0)
                            {
                                if ((fd.dwFileAttributes & (uint)FileAttributes.ReparsePoint) == 0) stack.Push(full);
                                continue;
                            }
                            if ((fd.dwFileAttributes & (uint)(FileAttributes.System | FileAttributes.Offline)) != 0) continue;
                            if ((fd.dwFileAttributes & 0x00400000) != 0) continue; // 클라우드에만 있는 파일 (받지 않음)
                            long len = ((long)fd.nFileSizeHigh << 32) | fd.nFileSizeLow;
                            if (len < o.MinSize) continue;
                            List<DupFile> l;
                            if (!bySize.TryGetValue(len, out l)) { l = new List<DupFile>(); bySize[len] = l; }
                            l.Add(new DupFile { Path = full, Size = len, Created = Native.ToDate(fd.ftCreationTime), Modified = Native.ToDate(fd.ftLastWriteTime) });
                            if (++listed % 2000 == 0 && progress != null) progress("파일 " + Fmt.Count(listed) + "개 확인 중");
                        } while (Native.FindNextFile(h, out fd));
                    }
                    finally { Native.FindClose(h); }
                }
            }
            var candidates = bySize.Values.Where(l => l.Count > 1).ToList();
            if (progress != null) progress("크기가 같은 묶음 " + Fmt.Count(candidates.Count) + "개 비교 중");

            // 2) 앞·뒤 비교 → 3) 내용 비교
            var groups = new List<DupGroup>();
            int done = 0;
            var opts = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Math.Min(6, Environment.ProcessorCount)), CancellationToken = ct };
            try
            {
                Parallel.ForEach(candidates, opts, same =>
                {
                    foreach (var quick in same.GroupBy(f => Quick(f)).Where(g => g.Key != null && g.Count() > 1))
                    {
                        foreach (var full in quick.GroupBy(f => Full(f)).Where(g => g.Key != null && g.Count() > 1))
                        {
                            var g = new DupGroup { Size = full.First().Size, Files = full.ToList() };
                            g.Kind = KindOf(g.Files[0].Path);
                            Advise(g);
                            lock (groups) groups.Add(g);
                        }
                    }
                    int n = Interlocked.Increment(ref done);
                    if (progress != null && n % 50 == 0) progress("내용 비교 " + n + " / " + candidates.Count);
                });
            }
            catch (OperationCanceledException) { }
            SaveCache();
            return groups.OrderByDescending(g => g.Waste).ToList();
        }

        private static string Quick(DupFile f)
        {
            try
            {
                using (var s = new FileStream(f.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024))
                {
                    const int n = 32 * 1024;
                    var buf = new byte[Math.Min(n, f.Size) * (f.Size > n ? 2 : 1)];
                    int r = ReadAt(s, 0, buf, 0, (int)Math.Min(n, f.Size));
                    int total = r;
                    if (f.Size > n) total += ReadAt(s, f.Size - n, buf, r, n);
                    return XxHash64.Hash(buf, 0, total).ToString("x16");
                }
            }
            catch { return null; }
        }

        private static string Full(DupFile f)
        {
            var key = f.Path + "|" + f.Size + "|" + f.Modified.Ticks;
            lock (_cache) { string hit; if (_cache.TryGetValue(key, out hit)) return hit; }
            string h = null;
            try
            {
                using (var s = new FileStream(f.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20))
                {
                    var x = new XxHash64();
                    var buf = new byte[1 << 20];
                    if (f.Size <= 64L * 1024 * 1024)
                    {
                        int r;
                        while ((r = s.Read(buf, 0, buf.Length)) > 0) x.Update(buf, 0, r);
                    }
                    else
                    {
                        // 큰 파일: 고르게 16곳에서 1MB씩 (마지막 대조는 지우기 직전에 바이트 단위로)
                        for (int i = 0; i < 16; i++)
                        {
                            long pos = (long)((f.Size - buf.Length) * (i / 15.0));
                            int r = ReadAt(s, pos, buf, 0, buf.Length);
                            x.Update(buf, 0, r);
                        }
                    }
                    h = x.Digest().ToString("x16") + (f.Size > 64L * 1024 * 1024 ? "s" : "");
                }
            }
            catch { return null; }
            lock (_cache) _cache[key] = h;
            return h;
        }

        private static int ReadAt(Stream s, long pos, byte[] buf, int off, int count)
        {
            s.Position = pos;
            int total = 0;
            while (total < count)
            {
                int r = s.Read(buf, off + total, count - total);
                if (r <= 0) break;
                total += r;
            }
            return total;
        }

        // ───── 남길 파일 추천 ─────
        private static readonly Regex CopyName = new Regex(@"(\(\d+\)|\s-\s복사본|복사본|\scopy(\s\d+)?|_copy|\s\[\d+\])(\.[^.]+)?$", RegexOptions.IgnoreCase);

        public static void Advise(DupGroup g)
        {
            var downloads = AppPaths.Downloads;
            var desktop = AppPaths.Desktop;
            var kakao = System.IO.Path.Combine(AppPaths.Documents, "카카오톡 받은 파일");
            var temp = System.IO.Path.GetTempPath();
            var pf = new[] { AppPaths.ProgramFiles, AppPaths.ProgramFilesX86, AppPaths.Windows, AppPaths.ProgramData };
            var sysDrive = AppPaths.SystemRoot;
            Func<DupFile, int> score = f =>
            {
                int s = 0;
                if (AppPaths.IsUnder(f.Path, downloads) || AppPaths.IsUnder(f.Path, kakao) || AppPaths.IsUnder(f.Path, temp)) s -= 30;
                if (AppPaths.IsUnder(f.Path, desktop)) s -= 15;
                if (CopyName.IsMatch(System.IO.Path.GetFileNameWithoutExtension(f.Path) + System.IO.Path.GetExtension(f.Path))) s -= 20;
                if (f.Path.IndexOf("\\backup", StringComparison.OrdinalIgnoreCase) >= 0 || f.Path.IndexOf("백업", StringComparison.Ordinal) >= 0) s += 10;
                s -= f.Path.Count(c => c == '\\') > 8 ? 2 : 0;
                return s;
            };
            foreach (var f in g.Files)
            {
                if (pf.Any(p => AppPaths.IsUnder(f.Path, p))) { f.Advice = DupAdvice.Caution; f.Why = "프로그램 폴더 안에 있어요. 지우면 그 프로그램이 고장 날 수 있어요."; }
            }
            var keep = g.Files.Where(f => f.Advice != DupAdvice.Caution).OrderByDescending(score).ThenBy(f => f.Created).FirstOrDefault()
                       ?? g.Files.OrderBy(f => f.Created).First();
            foreach (var f in g.Files)
            {
                if (f == keep) { f.Advice = DupAdvice.Keep; f.Why = "남길 파일이에요. 정리된 곳에 있거나 먼저 만든 원본이에요."; f.Checked = false; continue; }
                if (f.Advice == DupAdvice.Caution) { f.Checked = false; continue; }
                bool otherDrive = !string.Equals(System.IO.Path.GetPathRoot(f.Path), System.IO.Path.GetPathRoot(keep.Path), StringComparison.OrdinalIgnoreCase);
                bool backup = f.Path.IndexOf("backup", StringComparison.OrdinalIgnoreCase) >= 0 || f.Path.IndexOf("백업", StringComparison.Ordinal) >= 0;
                if (otherDrive && backup) { f.Advice = DupAdvice.Backup; f.Why = "다른 드라이브에 둔 백업이라 남겨 둬요."; f.Checked = false; continue; }
                f.Advice = DupAdvice.Delete;
                if (AppPaths.IsUnder(f.Path, downloads)) f.Why = "다운로드 폴더에 있는 사본이에요.";
                else if (AppPaths.IsUnder(f.Path, kakao)) f.Why = "카카오톡으로 받은 파일의 사본이에요.";
                else if (AppPaths.IsUnder(f.Path, desktop)) f.Why = "바탕화면에 있는 사본이에요.";
                else if (CopyName.IsMatch(System.IO.Path.GetFileName(f.Path))) f.Why = "이름에 '(1)'이나 '복사본'이 붙은 사본이에요.";
                else f.Why = "내용이 똑같은 사본이에요.";
                f.Checked = true;
            }
        }

        public static string KindOf(string path)
        {
            var e = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (new[] { ".jpg", ".jpeg", ".png", ".heic", ".gif", ".bmp", ".webp", ".raw", ".cr2", ".nef", ".dng", ".tif", ".tiff" }.Contains(e)) return "사진";
            if (new[] { ".mp4", ".mov", ".mkv", ".avi", ".wmv", ".m4v", ".webm", ".ts" }.Contains(e)) return "영상";
            if (new[] { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg" }.Contains(e)) return "음악";
            if (new[] { ".hwp", ".hwpx", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".csv" }.Contains(e)) return "문서";
            if (new[] { ".zip", ".7z", ".rar", ".alz", ".egg", ".tar", ".gz" }.Contains(e)) return "압축";
            if (new[] { ".exe", ".msi", ".msix", ".iso", ".img" }.Contains(e)) return "설치 파일";
            return "기타";
        }

        /// <summary>지우기 직전 대조: 남길 파일과 내용이 완전히 같은지 (바이트 단위)</summary>
        public static bool SameBytes(string a, string b)
        {
            try
            {
                var fa = new FileInfo(a); var fb = new FileInfo(b);
                if (!fa.Exists || !fb.Exists || fa.Length != fb.Length) return false;
                using (var sa = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20))
                using (var sb = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20))
                {
                    var ba = new byte[1 << 20]; var bb = new byte[1 << 20];
                    while (true)
                    {
                        int ra = ReadAt(sa, sa.Position, ba, 0, ba.Length);
                        int rb = ReadAt(sb, sb.Position, bb, 0, bb.Length);
                        if (ra != rb) return false;
                        if (ra == 0) return true;
                        for (int i = 0; i < ra; i++) if (ba[i] != bb[i]) return false;
                    }
                }
            }
            catch { return false; }
        }

        /// <summary>체크한 사본을 휴지통으로 — 묶음마다 최소 1개는 남기고, 남길 파일과 바이트 단위로 같은 것만</summary>
        public static long Remove(IEnumerable<DupGroup> groups, Action<string> progress, out int skipped)
        {
            long freed = 0;
            skipped = 0;
            var toRecycle = new List<string>();
            foreach (var g in groups)
            {
                var keep = g.Files.FirstOrDefault(f => !f.Checked);
                if (keep == null) { skipped += g.Files.Count; continue; } // 한 묶음 전부 삭제는 막음
                foreach (var f in g.Files.Where(x => x.Checked))
                {
                    if (progress != null) progress(System.IO.Path.GetFileName(f.Path));
                    if (!SameBytes(keep.Path, f.Path)) { skipped++; continue; }
                    toRecycle.Add(f.Path);
                    freed += f.Size;
                }
            }
            if (toRecycle.Count > 0 && !Files.ToRecycleBin(toRecycle)) Log.Write("중복 파일 일부를 휴지통으로 옮기지 못함");
            return freed;
        }

        // ───── 해시 기록 (바뀌지 않은 파일은 다시 읽지 않음) ─────
        private static void LoadCache()
        {
            if (_cache != null) return;
            _cache = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(CachePath)) return;
                foreach (var line in File.ReadLines(CachePath, Encoding.UTF8))
                {
                    int t = line.LastIndexOf('\t');
                    if (t > 0) _cache[line.Substring(0, t)] = line.Substring(t + 1);
                }
            }
            catch { }
        }

        private static void SaveCache()
        {
            try
            {
                lock (_cache)
                {
                    var lines = _cache.Where(kv => kv.Value != null).Take(200000).Select(kv => kv.Key + "\t" + kv.Value);
                    File.WriteAllLines(CachePath, lines, Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void ClearCache()
        {
            _cache = new Dictionary<string, string>();
            try { File.Delete(CachePath); } catch { }
        }
    }

    /// <summary>xxHash64 (빠른 비암호 해시)</summary>
    public sealed class XxHash64
    {
        private const ulong P1 = 11400714785074694791UL, P2 = 14029467366897019727UL, P3 = 1609587929392839161UL, P4 = 9650029242287828579UL, P5 = 2870177450012600261UL;
        private ulong _v1 = unchecked(P1 + P2), _v2 = P2, _v3 = 0, _v4 = unchecked(0 - P1);
        private readonly byte[] _buf = new byte[32];
        private int _bufLen;
        private ulong _total;

        private static ulong Rol(ulong x, int r) { return (x << r) | (x >> (64 - r)); }
        private static ulong Round(ulong acc, ulong input) { unchecked { acc += input * P2; acc = Rol(acc, 31); acc *= P1; return acc; } }
        private static ulong Merge(ulong acc, ulong val) { unchecked { val = Round(0, val); acc ^= val; acc = acc * P1 + P4; return acc; } }

        public void Update(byte[] data, int off, int len)
        {
            _total += (ulong)len;
            if (_bufLen + len < 32)
            {
                Buffer.BlockCopy(data, off, _buf, _bufLen, len);
                _bufLen += len;
                return;
            }
            if (_bufLen > 0)
            {
                int fill = 32 - _bufLen;
                Buffer.BlockCopy(data, off, _buf, _bufLen, fill);
                Stripe(_buf, 0);
                off += fill; len -= fill; _bufLen = 0;
            }
            while (len >= 32) { Stripe(data, off); off += 32; len -= 32; }
            if (len > 0) { Buffer.BlockCopy(data, off, _buf, 0, len); _bufLen = len; }
        }

        private void Stripe(byte[] d, int o)
        {
            _v1 = Round(_v1, BitConverter.ToUInt64(d, o));
            _v2 = Round(_v2, BitConverter.ToUInt64(d, o + 8));
            _v3 = Round(_v3, BitConverter.ToUInt64(d, o + 16));
            _v4 = Round(_v4, BitConverter.ToUInt64(d, o + 24));
        }

        public ulong Digest()
        {
            unchecked
            {
                ulong h;
                if (_total >= 32)
                {
                    h = Rol(_v1, 1) + Rol(_v2, 7) + Rol(_v3, 12) + Rol(_v4, 18);
                    h = Merge(h, _v1); h = Merge(h, _v2); h = Merge(h, _v3); h = Merge(h, _v4);
                }
                else h = P5;
                h += _total;
                int i = 0;
                while (i + 8 <= _bufLen) { h ^= Round(0, BitConverter.ToUInt64(_buf, i)); h = Rol(h, 27) * P1 + P4; i += 8; }
                if (i + 4 <= _bufLen) { h ^= (ulong)BitConverter.ToUInt32(_buf, i) * P1; h = Rol(h, 23) * P2 + P3; i += 4; }
                while (i < _bufLen) { h ^= _buf[i] * P5; h = Rol(h, 11) * P1; i++; }
                h ^= h >> 33; h *= P2; h ^= h >> 29; h *= P3; h ^= h >> 32;
                return h;
            }
        }

        public static ulong Hash(byte[] data, int off, int len)
        {
            var x = new XxHash64();
            x.Update(data, off, len);
            return x.Digest();
        }
    }
}
