using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FeatherClean.Core
{
    public sealed class FolderNode
    {
        public string Name;
        public string Path;
        public long Size;
        public long Files;
        public FolderNode Parent;
        public List<FolderNode> Children = new List<FolderNode>();
        public long OwnFiles;     // 이 폴더 바로 안의 파일 크기
        public bool Denied;
    }

    public sealed class BigFile
    {
        public string Path;
        public long Size;
        public DateTime Modified;
        public bool Checked;
    }

    public sealed class SpaceResult
    {
        public FolderNode Root;
        public List<BigFile> Biggest = new List<BigFile>();
        public long Files;
        public int Denied;
        public TimeSpan Took;
    }

    /// <summary>
    /// 용량 분석 — 폴더 트리를 한 번 다 재어 두고(드릴다운은 바로), 가장 큰 파일 100개도 함께 모음.
    /// 윗단 폴더는 나눠서 동시에 잼 (SSD에서 빠름)
    /// </summary>
    public static class SpaceScanner
    {
        public static SpaceResult Scan(string rootPath, int topFiles, Action<string, long> progress, CancellationToken ct)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = new SpaceResult();
            var root = new FolderNode { Name = rootPath, Path = rootPath };
            var big = new TopN(topFiles);
            long files = 0;
            int denied = 0;
            long lastReport = 0;

            Native.WIN32_FIND_DATA fd;
            var subdirs = new List<FolderNode>();
            var h = Native.FindFirstFileEx(Path.Combine(rootPath, "*"), Native.FindExInfoBasic, out fd, 0, IntPtr.Zero, Native.FIND_FIRST_EX_LARGE_FETCH);
            if (h != Native.INVALID_HANDLE_VALUE)
            {
                try
                {
                    do
                    {
                        if (fd.cFileName == "." || fd.cFileName == "..") continue;
                        var full = Path.Combine(rootPath, fd.cFileName);
                        if ((fd.dwFileAttributes & (uint)FileAttributes.Directory) != 0)
                        {
                            if ((fd.dwFileAttributes & (uint)FileAttributes.ReparsePoint) != 0) continue;
                            var n = new FolderNode { Name = fd.cFileName, Path = full, Parent = root };
                            subdirs.Add(n);
                        }
                        else
                        {
                            long len = ((long)fd.nFileSizeHigh << 32) | fd.nFileSizeLow;
                            root.OwnFiles += len;
                            root.Files++;
                            big.Add(full, len, Native.ToDate(fd.ftLastWriteTime));
                        }
                    } while (Native.FindNextFile(h, out fd));
                }
                finally { Native.FindClose(h); }
            }
            else root.Denied = true;

            var opts = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Math.Min(8, Environment.ProcessorCount)), CancellationToken = ct };
            try
            {
                Parallel.ForEach(subdirs, opts, sub =>
                {
                    long f = 0; int d = 0;
                    Walk(sub, big, ref f, ref d, ct, p =>
                    {
                        if (progress == null) return;
                        long now = Environment.TickCount;
                        if (now - Interlocked.Read(ref lastReport) > 150) { Interlocked.Exchange(ref lastReport, now); progress(p, Interlocked.Read(ref files)); }
                    });
                    Interlocked.Add(ref files, f);
                    Interlocked.Add(ref denied, d);
                });
            }
            catch (OperationCanceledException) { }
            root.Children = subdirs;
            Sum(root);
            res.Root = root;
            res.Files = files + root.Files;
            res.Denied = denied;
            res.Biggest = big.Result();
            res.Took = sw.Elapsed;
            return res;
        }

        private static void Walk(FolderNode node, TopN big, ref long files, ref int denied, CancellationToken ct, Action<string> tick)
        {
            if (ct.IsCancellationRequested) return;
            tick(node.Path);
            Native.WIN32_FIND_DATA fd;
            var h = Native.FindFirstFileEx(Path.Combine(node.Path, "*"), Native.FindExInfoBasic, out fd, 0, IntPtr.Zero, Native.FIND_FIRST_EX_LARGE_FETCH);
            if (h == Native.INVALID_HANDLE_VALUE) { node.Denied = true; denied++; return; }
            try
            {
                do
                {
                    if (fd.cFileName == "." || fd.cFileName == "..") continue;
                    var full = node.Path + "\\" + fd.cFileName;
                    if ((fd.dwFileAttributes & (uint)FileAttributes.Directory) != 0)
                    {
                        if ((fd.dwFileAttributes & (uint)FileAttributes.ReparsePoint) != 0) continue;
                        node.Children.Add(new FolderNode { Name = fd.cFileName, Path = full, Parent = node });
                    }
                    else
                    {
                        long len = ((long)fd.nFileSizeHigh << 32) | fd.nFileSizeLow;
                        node.OwnFiles += len;
                        node.Files++;
                        files++;
                        big.Add(full, len, Native.ToDate(fd.ftLastWriteTime));
                    }
                } while (Native.FindNextFile(h, out fd));
            }
            finally { Native.FindClose(h); }
            foreach (var c in node.Children) Walk(c, big, ref files, ref denied, ct, tick);
        }

        private static long Sum(FolderNode n)
        {
            long s = n.OwnFiles, f = n.Files;
            foreach (var c in n.Children) { s += Sum(c); f += c.Files; }
            n.Size = s;
            n.Files = f;
            n.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
            return s;
        }

        /// <summary>가장 큰 파일 N개 (여러 스레드에서 넣음)</summary>
        private sealed class TopN
        {
            private readonly int _n;
            private readonly SortedSet<Tuple<long, string, DateTime>> _set = new SortedSet<Tuple<long, string, DateTime>>(Comparer<Tuple<long, string, DateTime>>.Create((a, b) =>
            {
                int c = a.Item1.CompareTo(b.Item1);
                return c != 0 ? c : string.CompareOrdinal(a.Item2, b.Item2);
            }));
            private long _min;

            public TopN(int n) { _n = n; }

            public void Add(string path, long size, DateTime mod)
            {
                if (size <= Interlocked.Read(ref _min) && _set.Count >= _n) return;
                lock (_set)
                {
                    _set.Add(Tuple.Create(size, path, mod));
                    if (_set.Count > _n) _set.Remove(_set.Min);
                    if (_set.Count >= _n) Interlocked.Exchange(ref _min, _set.Min.Item1);
                }
            }

            public List<BigFile> Result()
            {
                lock (_set) return _set.Reverse().Select(t => new BigFile { Path = t.Item2, Size = t.Item1, Modified = t.Item3 }).ToList();
            }
        }
    }
}
