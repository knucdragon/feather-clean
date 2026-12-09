using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace FeatherClean.Core
{
    public enum JunkMode
    {
        Contents,     // 폴더 안을 비움 (폴더는 남김)
        Whole,        // 폴더째 휴지통으로
        Files,        // 패턴에 맞는 파일만
        RecycleBin,   // 휴지통 비우기
        OldInstallers // 다운로드 폴더의 오래된 설치 파일 (하나씩 고름)
    }

    public sealed class JunkFile
    {
        public string Path;
        public long Size;
        public DateTime Modified;
        public bool Checked = true;
    }

    public sealed class JunkItem
    {
        public string Id;
        public string Group;      // 윈도 · 브라우저 · 앱과 그래픽 · 개발 도구 · 설치 잔재 · 다운로드
        public string Emoji;
        public string Name;
        public string Desc;
        public string Impact;
        public JunkMode Mode;
        public string[] Paths = new string[0];
        public string Pattern;    // Files 모드: *.dmp 등
        public TimeSpan? OlderThan;
        public bool ToRecycle;    // 개인 파일 쪽 — 휴지통으로
        public bool NeedsAdmin;
        public bool DefaultOn = true;
        public bool Safe = true;  // '추천대로 한 번에 정리'에 넣어도 되는 항목

        // 검사 결과
        public long Size;
        public int Count;
        public bool Checked;
        public bool Blocked;      // 관리자 권한이 없어 못 읽음
        public List<JunkFile> FileList; // OldInstallers
        public List<string> FoundPaths = new List<string>();

        public bool HasAnything { get { return Size > 0 || Count > 0; } }
    }

    public sealed class CleanResult
    {
        public long Freed;
        public int Skipped;
        public List<string> Notes = new List<string>();
    }

    /// <summary>청소 항목 — 지난 PC 정리 도우미의 '정리 가능 항목' + 벤치마크에서 가져온 항목</summary>
    public static class JunkCatalog
    {
        public static List<JunkItem> Build(IList<InstalledApp> apps)
        {
            var local = AppPaths.Local;
            var roam = AppPaths.Roaming;
            var user = AppPaths.User;
            var win = AppPaths.Windows;
            var pd = AppPaths.ProgramData;
            var root = AppPaths.SystemRoot;
            var list = new List<JunkItem>();
            Func<string, bool> installed = n => apps != null && apps.Any(a => a.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);

            // ── 윈도 ──
            list.Add(new JunkItem { Id = "temp-user", Group = "윈도우", Emoji = "hourglass", Name = "임시 파일", Desc = "프로그램이 쓰고 남긴 임시 파일이에요. 하루 넘은 것만 지워요.", Impact = "지워도 PC에 영향을 주지 않아요. 쓰는 중인 파일은 알아서 건너뛰어요.", Mode = JunkMode.Contents, Paths = new[] { Path.GetTempPath() }, OlderThan = TimeSpan.FromDays(1) });
            list.Add(new JunkItem { Id = "temp-win", Group = "윈도우", Emoji = "hourglass", Name = "윈도우 임시 파일", Desc = "윈도우가 쓰고 남긴 임시 파일(C:\\Windows\\Temp)이에요. 하루 넘은 것만 지워요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(win, "Temp") }, OlderThan = TimeSpan.FromDays(1), NeedsAdmin = true });
            list.Add(new JunkItem { Id = "recycle", Group = "윈도우", Emoji = "trash", Name = "휴지통", Desc = "지운 파일을 잠시 보관하는 곳이에요.", Impact = "⚠ 비우면 안에 있던 파일을 되살릴 수 없어요. 먼저 열어서 확인해 보세요.", Mode = JunkMode.RecycleBin, DefaultOn = false, Safe = false });
            list.Add(new JunkItem { Id = "wer-user", Group = "윈도우", Emoji = "warn", Name = "오류 보고서·충돌 덤프", Desc = "프로그램이 갑자기 꺼질 때 남긴 진단 파일이에요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(local, "CrashDumps"), Path.Combine(local, @"Microsoft\Windows\WER") } });
            list.Add(new JunkItem { Id = "wer-sys", Group = "윈도우", Emoji = "warn", Name = "윈도우 오류 보고서 (전체)", Desc = "윈도우 오류를 진단하려고 남긴 파일이에요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(pd, @"Microsoft\Windows\WER") }, NeedsAdmin = true });
            list.Add(new JunkItem { Id = "memdump", Group = "윈도우", Emoji = "memory", Name = "메모리 덤프", Desc = "블루스크린이 떴을 때 남은 메모리 기록이에요.", Impact = "원인을 따로 살펴볼 게 아니라면 지워도 괜찮아요.", Mode = JunkMode.Files, Paths = new[] { win, Path.Combine(win, "Minidump") }, Pattern = "*.dmp", NeedsAdmin = true });
            list.Add(new JunkItem { Id = "thumb", Group = "윈도우", Emoji = "pages", Name = "썸네일 캐시", Desc = "탐색기가 사진 미리 보기를 빨리 보여 주려고 모아 둔 그림이에요.", Impact = "지우면 폴더를 처음 열 때 미리 보기를 다시 만드느라 잠깐 느려져요.", Mode = JunkMode.Files, Paths = new[] { Path.Combine(local, @"Microsoft\Windows\Explorer") }, Pattern = "thumbcache_*.db", DefaultOn = false });
            list.Add(new JunkItem { Id = "wu", Group = "윈도우", Emoji = "inbox", Name = "윈도우 업데이트 받은 파일", Desc = "설치를 마친 윈도우 업데이트 파일이에요.", Impact = "지워도 PC에 영향을 주지 않아요. 필요하면 윈도우가 다시 받아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(win, @"SoftwareDistribution\Download") }, OlderThan = TimeSpan.FromDays(3), NeedsAdmin = true });
            list.Add(new JunkItem { Id = "do", Group = "윈도우", Emoji = "globe", Name = "전달 최적화 파일", Desc = "다른 PC와 업데이트를 나누려고 보관해 둔 파일이에요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache") }, NeedsAdmin = true });

            // ── 브라우저 (캐시만 — 쿠키·로그인·방문 기록은 건드리지 않음) ──
            AddChromium(list, "chrome", "크롬", Path.Combine(local, @"Google\Chrome\User Data"));
            AddChromium(list, "edge", "엣지", Path.Combine(local, @"Microsoft\Edge\User Data"));
            AddChromium(list, "whale", "웨일", Path.Combine(local, @"Naver\Naver Whale\User Data"));
            AddChromium(list, "brave", "브레이브", Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data"));
            var ffProfiles = Path.Combine(local, @"Mozilla\Firefox\Profiles");
            if (Directory.Exists(ffProfiles))
            {
                var dirs = SafeDirs(ffProfiles).Select(d => Path.Combine(d, "cache2")).ToArray();
                list.Add(new JunkItem { Id = "firefox", Group = "브라우저", Emoji = "globe", Name = "파이어폭스 캐시", Desc = "웹 페이지를 빨리 열려고 저장해 둔 파일이에요.", Impact = "로그인과 방문 기록은 그대로예요. 처음 여는 페이지만 조금 느려져요.", Mode = JunkMode.Contents, Paths = dirs });
            }

            // ── 앱·그래픽 캐시 ──
            list.Add(new JunkItem { Id = "gpu", Group = "앱과 그래픽", Emoji = "desktop", Name = "그래픽 셰이더 캐시", Desc = "게임과 그래픽 프로그램이 화면을 빨리 그리려고 저장해 둔 파일이에요.", Impact = "지우면 게임을 처음 켤 때 잠깐 다시 만들어요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(local, @"NVIDIA\DXCache"), Path.Combine(local, @"NVIDIA\GLCache"), Path.Combine(local, @"AMD\DxCache"), Path.Combine(local, @"AMD\DxcCache"), Path.Combine(local, @"AMD\GLCache"), Path.Combine(local, @"AMD\VkCache"), Path.Combine(local, "D3DSCache"), Path.Combine(local, @"Intel\ShaderCache") }, DefaultOn = false });
            list.Add(new JunkItem { Id = "discord", Group = "앱과 그래픽", Emoji = "speech", Name = "디스코드 캐시", Desc = "디스코드가 이미지와 영상을 빨리 보여 주려고 저장해 둔 파일이에요.", Impact = "지워도 대화와 설정은 그대로예요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(roam, @"discord\Cache"), Path.Combine(roam, @"discord\Code Cache"), Path.Combine(roam, @"discord\GPUCache") } });
            list.Add(new JunkItem { Id = "teams", Group = "앱과 그래픽", Emoji = "people", Name = "팀즈 캐시", Desc = "예전 팀즈가 저장해 둔 임시 파일이에요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(roam, @"Microsoft\Teams\Cache"), Path.Combine(roam, @"Microsoft\Teams\Code Cache"), Path.Combine(roam, @"Microsoft\Teams\GPUCache") } });
            list.Add(new JunkItem { Id = "steamweb", Group = "앱과 그래픽", Emoji = "game", Name = "스팀 웹 캐시", Desc = "스팀 상점 화면을 빨리 보여 주려고 저장해 둔 파일이에요.", Impact = "지워도 게임에는 영향을 주지 않아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(local, @"Steam\htmlcache") } });
            list.Add(new JunkItem { Id = "kakao-temp", Group = "앱과 그래픽", Emoji = "speech", Name = "카카오톡 임시 파일", Desc = "카카오톡이 사진 미리 보기용으로 저장해 둔 임시 파일이에요.", Impact = "받은 파일과 대화 내용은 그대로예요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(local, @"Kakao\KakaoTalk\Temp") } });

            // ── 개발 도구 ──
            list.Add(new JunkItem { Id = "dev", Group = "개발 도구", Emoji = "toolbox", Name = "개발 도구 캐시", Desc = "npm·pip·yarn·NuGet이 받아 둔 패키지 파일이에요.", Impact = "다음에 설치할 때 인터넷으로 다시 받아요.", Mode = JunkMode.Contents, Paths = new[] { Path.Combine(local, @"npm-cache\_cacache"), Path.Combine(local, @"pip\cache"), Path.Combine(local, @"Yarn\Cache"), Path.Combine(local, @"NuGet\v3-cache"), Path.Combine(local, @"NuGet\plugins-cache") }, DefaultOn = false, Safe = false });

            // ── 설치 잔재 (폴더째 휴지통으로) ──
            list.Add(new JunkItem { Id = "drv-amd", Group = "남은 설치 파일", Emoji = "package", Name = "AMD 드라이버 설치 파일 (C:\\AMD)", Desc = "드라이버를 설치할 때 압축을 풀어 둔 폴더예요.", Impact = "드라이버는 이미 설치돼 있어서 지워도 괜찮아요.", Mode = JunkMode.Whole, Paths = new[] { root + "AMD" }, ToRecycle = true });
            list.Add(new JunkItem { Id = "drv-nv", Group = "남은 설치 파일", Emoji = "package", Name = "엔비디아 드라이버 설치 파일 (C:\\NVIDIA)", Desc = "드라이버를 설치할 때 압축을 풀어 둔 폴더예요.", Impact = "드라이버는 이미 설치돼 있어서 지워도 괜찮아요.", Mode = JunkMode.Whole, Paths = new[] { root + "NVIDIA" }, ToRecycle = true });
            list.Add(new JunkItem { Id = "drv-3dp", Group = "남은 설치 파일", Emoji = "package", Name = "3DP 드라이버 설치 파일 (C:\\3DP)", Desc = "3DP Chip·Net이 받아 둔 드라이버 설치 파일이에요.", Impact = "드라이버는 이미 설치돼 있어서 지워도 괜찮아요.", Mode = JunkMode.Whole, Paths = new[] { root + "3DP" }, ToRecycle = true });
            list.Add(new JunkItem { Id = "drv-intel", Group = "남은 설치 파일", Emoji = "package", Name = "인텔 설치 기록 (C:\\Intel)", Desc = "인텔 드라이버를 설치하며 남긴 기록과 임시 파일이에요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Whole, Paths = new[] { root + "Intel" }, ToRecycle = true, DefaultOn = false });
            list.Add(new JunkItem { Id = "upg", Group = "남은 설치 파일", Emoji = "cd", Name = "윈도우 업그레이드 후 남은 파일", Desc = "윈도우를 업그레이드하고 남은 파일이에요(Windows10Upgrade, $WINDOWS.~BT 등).", Impact = "업그레이드를 마쳤다면 지워도 괜찮아요.", Mode = JunkMode.Whole, Paths = new[] { root + "Windows10Upgrade", root + "$WINDOWS.~BT", root + "$Windows.~WS", root + "ESD" }, ToRecycle = false, NeedsAdmin = true });

            // ── 지운 프로그램의 잔재 폴더 (프로그램이 없을 때만) ──
            if (!installed("LM Studio"))
                list.Add(new JunkItem { Id = "orphan-lmstudio", Group = "남은 설치 파일", Emoji = "puzzle", Name = "LM Studio가 남긴 파일 (.lmstudio)", Desc = "LM Studio는 지웠는데 모델과 설정 파일만 남아 있어요.", Impact = "나중에 다시 설치하면 모델을 새로 받아야 해요.", Mode = JunkMode.Whole, Paths = new[] { Path.Combine(user, ".lmstudio"), Path.Combine(user, @".cache\lm-studio") }, ToRecycle = true });
            if (!installed("Pinokio"))
                list.Add(new JunkItem { Id = "orphan-pinokio", Group = "남은 설치 파일", Emoji = "puzzle", Name = "Pinokio가 남긴 파일", Desc = "Pinokio는 지웠는데 AI 앱과 모델 파일만 남아 있어요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Whole, Paths = new[] { root + "pinokio", Path.Combine(user, "pinokio") }, ToRecycle = true });
            if (!installed("Ollama"))
                list.Add(new JunkItem { Id = "orphan-ollama", Group = "남은 설치 파일", Emoji = "puzzle", Name = "Ollama가 남긴 파일 (.ollama)", Desc = "Ollama는 지웠는데 모델 파일만 남아 있어요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Whole, Paths = new[] { Path.Combine(user, ".ollama") }, ToRecycle = true });
            if (!installed("Docker"))
                list.Add(new JunkItem { Id = "orphan-docker", Group = "남은 설치 파일", Emoji = "puzzle", Name = "Docker가 남긴 파일", Desc = "Docker Desktop은 지웠는데 이미지 파일만 남아 있어요.", Impact = "지워도 PC에 영향을 주지 않아요.", Mode = JunkMode.Whole, Paths = new[] { Path.Combine(local, "Docker"), Path.Combine(user, ".docker") }, ToRecycle = true });

            // ── 다운로드 ──
            list.Add(new JunkItem { Id = "dl-installers", Group = "다운로드", Emoji = "inbox", Name = "다운로드 폴더의 오래된 설치 파일", Desc = "다운로드 폴더에 30일 넘게 남아 있는 설치 파일(exe·msi·msix)이에요. 하나씩 골라 휴지통으로 보내요.", Impact = "필요하면 다시 받으면 돼요.", Mode = JunkMode.OldInstallers, Paths = new[] { AppPaths.Downloads }, ToRecycle = true, OlderThan = TimeSpan.FromDays(30), Safe = false });

            foreach (var j in list) j.Checked = j.DefaultOn;
            return list;
        }

        private static void AddChromium(List<JunkItem> list, string id, string label, string userData)
        {
            if (!Directory.Exists(userData)) return;
            var paths = new List<string>();
            foreach (var prof in SafeDirs(userData))
            {
                var n = Path.GetFileName(prof);
                if (n != "Default" && !n.StartsWith("Profile ") && n != "Guest Profile") continue;
                paths.Add(Path.Combine(prof, @"Cache\Cache_Data"));
                paths.Add(Path.Combine(prof, "Code Cache"));
                paths.Add(Path.Combine(prof, "GPUCache"));
                paths.Add(Path.Combine(prof, @"Service Worker\ScriptCache"));
            }
            paths.Add(Path.Combine(userData, "ShaderCache"));
            paths.Add(Path.Combine(userData, "GrShaderCache"));
            list.Add(new JunkItem { Id = id, Group = "브라우저", Emoji = "globe", Name = label + " 캐시", Desc = "웹 페이지를 빨리 열려고 저장해 둔 파일이에요. 모든 프로필을 함께 정리해요.", Impact = "로그인, 쿠키, 방문 기록은 그대로예요. 브라우저를 닫고 정리하면 더 많이 지워져요.", Mode = JunkMode.Contents, Paths = paths.ToArray() });
        }

        private static IEnumerable<string> SafeDirs(string d)
        {
            try { return Directory.GetDirectories(d); } catch { return new string[0]; }
        }

        private static readonly string[] InstallerExt = { ".exe", ".msi", ".msix", ".msixbundle", ".appx" };

        /// <summary>항목 하나의 크기를 셈</summary>
        public static void Measure(JunkItem j)
        {
            j.Size = 0; j.Count = 0; j.Blocked = false; j.FoundPaths.Clear();
            try
            {
                switch (j.Mode)
                {
                    case JunkMode.RecycleBin:
                        var info = new Native.SHQUERYRBINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.SHQUERYRBINFO)) };
                        if (Native.SHQueryRecycleBin(null, ref info) == 0) { j.Size = info.i64Size; j.Count = (int)info.i64NumItems; }
                        break;
                    case JunkMode.Contents:
                    case JunkMode.Whole:
                        foreach (var p in j.Paths)
                        {
                            if (!Directory.Exists(p)) continue;
                            if (j.NeedsAdmin && !Env.IsAdmin && !CanList(p)) { j.Blocked = true; continue; }
                            int c = 0;
                            j.Size += Files.DirSize(p, j.Mode == JunkMode.Contents ? j.OlderThan : null, ref c);
                            j.Count += c;
                            j.FoundPaths.Add(p);
                        }
                        break;
                    case JunkMode.Files:
                        foreach (var p in j.Paths)
                        {
                            if (!Directory.Exists(p)) continue;
                            try
                            {
                                foreach (var f in Directory.EnumerateFiles(p, j.Pattern))
                                {
                                    try { j.Size += new FileInfo(f).Length; j.Count++; j.FoundPaths.Add(f); } catch { }
                                }
                            }
                            catch (UnauthorizedAccessException) { j.Blocked = true; }
                        }
                        break;
                    case JunkMode.OldInstallers:
                        j.FileList = new List<JunkFile>();
                        var cutoff = DateTime.Now - (j.OlderThan ?? TimeSpan.FromDays(30));
                        foreach (var p in j.Paths)
                        {
                            if (!Directory.Exists(p)) continue;
                            foreach (var f in Directory.EnumerateFiles(p))
                            {
                                var ext = Path.GetExtension(f).ToLowerInvariant();
                                if (!InstallerExt.Contains(ext)) continue;
                                var fi = new FileInfo(f);
                                if (fi.LastWriteTime > cutoff) continue;
                                j.FileList.Add(new JunkFile { Path = f, Size = fi.Length, Modified = fi.LastWriteTime });
                            }
                        }
                        j.FileList = j.FileList.OrderByDescending(x => x.Size).ToList();
                        j.Size = j.FileList.Sum(x => x.Size);
                        j.Count = j.FileList.Count;
                        break;
                }
            }
            catch (UnauthorizedAccessException) { j.Blocked = true; }
            catch (Exception ex) { Log.Write("청소 항목 검사 실패 " + j.Id + ": " + ex.Message); }
        }

        private static bool CanList(string p)
        {
            try { using (var e = Directory.EnumerateFileSystemEntries(p).GetEnumerator()) e.MoveNext(); return true; }
            catch { return false; }
        }

        /// <summary>항목 정리. 캐시·임시 파일은 바로 지우고, 개인 파일 쪽은 휴지통으로</summary>
        public static CleanResult Clean(JunkItem j, CancellationToken ct)
        {
            var r = new CleanResult();
            try
            {
                switch (j.Mode)
                {
                    case JunkMode.RecycleBin:
                        long before = j.Size;
                        int hr = Native.SHEmptyRecycleBin(IntPtr.Zero, null, Native.SHERB_NOCONFIRMATION | Native.SHERB_NOPROGRESSUI | Native.SHERB_NOSOUND);
                        if (hr == 0 || hr == unchecked((int)0x8000FFFF)) r.Freed = before;
                        break;
                    case JunkMode.Contents:
                        foreach (var p in j.Paths)
                        {
                            if (ct.IsCancellationRequested) break;
                            if (!Directory.Exists(p)) continue;
                            int sk = 0;
                            r.Freed += Files.DeleteContents(p, j.OlderThan, ref sk);
                            r.Skipped += sk;
                        }
                        break;
                    case JunkMode.Whole:
                        var targets = j.Paths.Where(Directory.Exists).ToList();
                        if (targets.Count == 0) break;
                        int c = 0;
                        long size = targets.Sum(t => Files.DirSize(t, null, ref c));
                        if (j.ToRecycle)
                        {
                            if (Files.ToRecycleBin(targets)) r.Freed = size;
                            else r.Notes.Add("휴지통으로 옮기지 못한 폴더가 있어요.");
                        }
                        else
                        {
                            foreach (var t in targets)
                            {
                                int sk = 0;
                                r.Freed += Files.DeleteContents(t, null, ref sk);
                                r.Skipped += sk;
                                try { Directory.Delete(t, false); } catch { }
                            }
                        }
                        break;
                    case JunkMode.Files:
                        foreach (var f in j.FoundPaths.ToList())
                        {
                            try { var len = new FileInfo(f).Length; File.Delete(f); r.Freed += len; }
                            catch { r.Skipped++; }
                        }
                        break;
                    case JunkMode.OldInstallers:
                        var pick = (j.FileList ?? new List<JunkFile>()).Where(x => x.Checked && File.Exists(x.Path)).ToList();
                        if (pick.Count > 0 && Files.ToRecycleBin(pick.Select(x => x.Path).ToList())) r.Freed = pick.Sum(x => x.Size);
                        break;
                }
            }
            catch (Exception ex) { r.Notes.Add(ex.Message); Log.Write("청소 실패 " + j.Id + ": " + ex.Message); }
            return r;
        }
    }
}
