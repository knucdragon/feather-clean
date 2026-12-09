using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>공간 — 폴더별 크기 / 큰 파일 / 중복 파일. 지우는 것은 모두 휴지통으로</summary>
    public sealed class SpacePage : PageBase
    {
        public static int Tab;
        private FolderNode _at;
        private SpaceResult _atOf;
        private TextBlock _progress;
        private readonly HashSet<string> _roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _minIdx = 0;
        private static readonly long[] MinSizes = { 1L << 20, 10L << 20, 100L << 20 };
        private static readonly string[] MinLabels = { "1MB 이상", "10MB 이상", "100MB 이상" };
        private string _dupKind = "전체";

        public SpacePage(MainWindow w) : base(w)
        {
            foreach (var p in new[] { AppPaths.Documents, AppPaths.Pictures, AppPaths.Videos, AppPaths.Downloads, AppPaths.Desktop })
                if (!string.IsNullOrEmpty(p)) _roots.Add(p);
        }

        public override string Id { get { return "space"; } }
        public override string Emoji { get { return "chart"; } }
        public override string Label { get { return "큰 파일 찾기"; } }
        public override string Tip { get { return "폴더별 크기·큰 파일·중복 파일"; } }
        public override void Refresh() { if (Tab != 2 && S.Space != null && S.Space.Root != null && !S.ScanningSpace) { _at = null; S.ScanSpace(S.Space.Root.Path); } else W.Render(); }

        public override void OnProgress()
        {
            if (_progress == null) return;
            _progress.Text = Tab == 2 ? S.DupProgress : S.SpaceProgress;
        }

        public override FrameworkElement Build()
        {
            _progress = null;
            var tabs = U.Segments(new[] { "폴더별 크기", "큰 파일", "중복 파일" }, Tab, i => { Tab = i; ResetScroll(); W.Render(); });
            var head = U.PageHead("chart", "큰 파일 찾기", "무엇이 공간을 차지하는지 보고, 필요 없는 것만 골라 휴지통으로 보내요.", tabs);
            if (Tab == 2) return Dups(head);
            return Tab == 1 ? BigFiles(head) : Folders(head);
        }

        // ───── 검사 대상 고르기 ─────
        private FrameworkElement Targets()
        {
            var p = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            var targets = new List<KeyValuePair<string, string>>();
            if (S.Info != null) foreach (var d in S.Info.Drives) targets.Add(new KeyValuePair<string, string>(d.Letter.TrimEnd(':', '\\') + " 드라이브", d.Letter.TrimEnd('\\') + "\\"));
            else foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed)) targets.Add(new KeyValuePair<string, string>(d.Name.TrimEnd('\\', ':') + " 드라이브", d.Name));
            targets.Add(new KeyValuePair<string, string>("내 사용자 폴더", AppPaths.User));
            targets.Add(new KeyValuePair<string, string>("다운로드", AppPaths.Downloads));
            foreach (var t in targets)
            {
                var path = t.Value;
                bool cur = S.Space != null && S.Space.Root != null && string.Equals(S.Space.Root.Path.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                var b = U.Btn(t.Key, () => { _at = null; S.ScanSpace(path); }, cur ? "Soft" : "Pill", t.Key.EndsWith("드라이브") ? "floppy" : "folder");
                b.Margin = new Thickness(0, 0, 6, 6);
                b.IsEnabled = !S.ScanningSpace;
                p.Children.Add(b);
            }
            return p;
        }

        private FrameworkElement Scanning(UIElement head, string text)
        {
            var body = new StackPanel();
            body.Children.Add(Targets());
            var v = U.Empty("m-search", text, null);
            _progress = U.Sub(Tab == 2 ? S.DupProgress : S.SpaceProgress, 12.5);
            _progress.HorizontalAlignment = HorizontalAlignment.Center;
            _progress.TextTrimming = TextTrimming.CharacterEllipsis;
            _progress.MaxWidth = 620;
            var stop = U.Btn("그만 보기", () =>
            {
                if (Tab == 2) { if (S.DupCts != null) S.DupCts.Cancel(); S.ScanningDups = false; }
                else { if (S.SpaceCts != null) S.SpaceCts.Cancel(); S.ScanningSpace = false; }
                S.Notify();
            }, "Pill");
            stop.HorizontalAlignment = HorizontalAlignment.Center;
            stop.Margin = new Thickness(0, 14, 0, 0);
            body.Children.Add(U.Card(U.V(v, _progress, stop), 20));
            return Frame(head, body);
        }

        // ───── 폴더별 크기 ─────
        private FrameworkElement Folders(UIElement head)
        {
            if (S.ScanningSpace) return Scanning(head, "폴더 크기를 재는 중이에요");
            var body = new StackPanel();
            body.Children.Add(Targets());
            if (S.Space == null || S.Space.Root == null)
            {
                body.Children.Add(U.Card(U.Empty("m-happy", "어디를 볼까요?", "위에서 드라이브나 폴더를 고르면 큰 폴더부터 보여 드려요. 시스템 드라이브는 1~2분쯤 걸릴 수 있어요."), 10));
                return Frame(head, body);
            }
            if (_atOf != S.Space) { _atOf = S.Space; _at = S.Space.Root; }
            if (_at == null) _at = S.Space.Root;

            // 경로 (눌러서 위로)
            var crumbs = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            var chain = new List<FolderNode>();
            for (var n = _at; n != null; n = n.Parent) chain.Insert(0, n);
            for (int i = 0; i < chain.Count; i++)
            {
                var n = chain[i];
                var b = U.Btn(i == 0 ? n.Path.TrimEnd('\\') : n.Name, () => { _at = n; ResetScroll(); W.Render(); }, i == chain.Count - 1 ? "Soft" : "Ghost");
                b.Margin = new Thickness(0, 0, 2, 4);
                crumbs.Children.Add(b);
                if (i < chain.Count - 1) crumbs.Children.Add(U.M(U.Sub("›", 14), 2, 6, 4, 0));
            }
            body.Children.Add(crumbs);

            var sum = U.Sub(Fmt.Size(_at.Size) + " · 파일 " + Fmt.Count((int)Math.Min(int.MaxValue, _at.Files)) + "개" +
                (_at == S.Space.Root ? " · " + S.Space.Took.TotalSeconds.ToString("0.0") + "초 걸림" + (S.Space.Denied > 0 ? " · 권한 없어 못 연 폴더 " + S.Space.Denied + "개" : "") : ""), 12.5);
            sum.Margin = new Thickness(4, 0, 0, 8);
            body.Children.Add(sum);

            var list = new StackPanel();
            long max = Math.Max(1, _at.Size);
            var kids = _at.Children.OrderByDescending(c => c.Size).Take(60).ToList();
            foreach (var c in kids)
            {
                var node = c;
                var g = Columns(Px(36), Px(260), Star(), Px(90), Auto);
                g.Children.Add(Emo.Img(c.Denied ? "lock" : "folder", 22));
                var name = U.T(c.Name, 13.5, FontWeights.SemiBold);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.ToolTip = c.Path;
                g.Children.Add(At(name, 1));
                var bar = U.Bar((double)c.Size / max, (double)c.Size / max > 0.4 ? Theme.Warn : Theme.Accent, 8);
                bar.VerticalAlignment = VerticalAlignment.Center;
                bar.Margin = new Thickness(8, 0, 12, 0);
                g.Children.Add(At(bar, 2));
                var sz = U.T(Fmt.Size(c.Size), 13, FontWeights.Bold);
                sz.HorizontalAlignment = HorizontalAlignment.Right;
                g.Children.Add(At(sz, 3));
                g.Children.Add(At(U.M(U.GlyphBtn(Emo.GFolder, () => Shell.ShowInExplorer(node.Path), "탐색기에서 열기", 30), 8, 0, 0, 0), 4));
                list.Children.Add(U.Row(g, null, 10, node.Children.Count > 0 ? (Action)(() => { _at = node; ResetScroll(); W.Render(); }) : null));
            }
            if (_at.OwnFiles > 0)
            {
                var g = Columns(Px(36), Star(), Px(90));
                g.Children.Add(Emo.Img("pages", 22));
                g.Children.Add(At(U.Sub("이 폴더 바로 안의 파일들", 13), 1));
                var sz = U.T(Fmt.Size(_at.OwnFiles), 13, FontWeights.Bold);
                sz.HorizontalAlignment = HorizontalAlignment.Right;
                g.Children.Add(At(sz, 2));
                list.Children.Add(U.Row(g, null, 10));
            }
            if (list.Children.Count == 0) list.Children.Add(U.Empty("m-sleepy", "안에 폴더가 없어요", null));
            body.Children.Add(U.Card(list, 6));
            var tip = U.Sub("폴더를 누르면 안으로 들어가요. 무엇인지 모르는 폴더는 '청소'나 '설치된 프로그램' 화면에서 정리하는 편이 안전해요.", 12, true);
            tip.Margin = new Thickness(4, 10, 0, 0);
            body.Children.Add(tip);
            return Frame(head, body, Footer(null, U.Btn("위로", () => { if (_at.Parent != null) { _at = _at.Parent; W.Render(); } }, "Pill"), U.Btn("큰 파일 보기", () => { Tab = 1; W.Render(); }, "Soft", "pages")));
        }

        // ───── 큰 파일 ─────
        private static bool SystemFile(string p)
        {
            return AppPaths.IsUnder(p, AppPaths.Windows) || AppPaths.IsUnder(p, AppPaths.ProgramFiles) || AppPaths.IsUnder(p, AppPaths.ProgramFilesX86)
                || AppPaths.IsUnder(p, AppPaths.ProgramData) || p.EndsWith("pagefile.sys", StringComparison.OrdinalIgnoreCase)
                || p.EndsWith("hiberfil.sys", StringComparison.OrdinalIgnoreCase) || p.EndsWith("swapfile.sys", StringComparison.OrdinalIgnoreCase)
                || p.IndexOf("\\$Recycle.Bin", StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf("\\System Volume Information", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private FrameworkElement BigFiles(UIElement head)
        {
            if (S.ScanningSpace) return Scanning(head, "큰 파일을 찾는 중이에요");
            var body = new StackPanel();
            body.Children.Add(Targets());
            if (S.Space == null)
            {
                body.Children.Add(U.Card(U.Empty("m-happy", "어디를 볼까요?", "드라이브나 폴더를 고르면 가장 큰 파일 100개를 보여 드려요."), 10));
                return Frame(head, body);
            }
            var list = new StackPanel();
            foreach (var f in S.Space.Biggest)
            {
                var ff = f;
                bool sys = SystemFile(f.Path);
                var g = Columns(Px(34), Px(36), Star(), Px(96), Px(90), Auto);
                var c = U.Check(f.Checked && !sys, v => { ff.Checked = v; W.Render(); });
                c.IsEnabled = !sys;
                g.Children.Add(c);
                g.Children.Add(At(Emo.Img(KindEmoji(f.Path), 22), 1));
                var name = U.V(U.H(U.T(Path.GetFileName(f.Path), 13.5, FontWeights.SemiBold), sys ? U.M(U.Chip("시스템 파일", Theme.Sub, Theme.Hover, "lock", 11), 8, 0, 0, 0) : null));
                var dir = U.Sub(Path.GetDirectoryName(f.Path), 12);
                dir.TextTrimming = TextTrimming.CharacterEllipsis;
                dir.ToolTip = f.Path;
                name.Children.Add(dir);
                g.Children.Add(At(name, 2));
                g.Children.Add(At(U.M(U.Sub(Fmt.Ago(f.Modified), 12), 8, 0, 0, 0), 3));
                var sz = U.T(Fmt.Size(f.Size), 13, FontWeights.Bold);
                sz.HorizontalAlignment = HorizontalAlignment.Right;
                g.Children.Add(At(sz, 4));
                g.Children.Add(At(U.M(U.GlyphBtn(Emo.GFolder, () => Shell.ShowInExplorer(ff.Path), "위치 열기", 30), 8, 0, 0, 0), 5));
                list.Children.Add(U.Row(g, null, 10, sys ? (Action)null : () => { c.IsChecked = c.IsChecked != true; }));
            }
            if (list.Children.Count == 0) list.Children.Add(U.Empty("m-sleepy", "큰 파일이 없어요", null));
            body.Children.Add(U.Card(list, 6));
            var picked = S.Space.Biggest.Where(f => f.Checked && !SystemFile(f.Path)).ToList();
            var left = U.V(U.T(picked.Count + "개 골랐어요 · " + Fmt.Size(picked.Sum(f => f.Size)), 15, FontWeights.Bold), U.Sub("줄을 누르면 골라져요. 휴지통으로 보내니 필요하면 되살릴 수 있어요.", 12));
            var go = U.Btn("휴지통으로", () => RecycleBig(picked), "Danger", "trash");
            go.IsEnabled = picked.Count > 0;
            return Frame(head, body, Footer(left, go));
        }

        private static string KindEmoji(string path)
        {
            switch (DupFinder.KindOf(path))
            {
                case "사진": return "camera";
                case "영상": return "cd";
                case "문서": return "memo";
                case "압축": return "package";
                case "설치 파일": return "inbox";
                default: return "pages";
            }
        }

        private void RecycleBig(List<BigFile> picked)
        {
            if (picked.Count == 0) return;
            if (!Ask.Confirm("trash", picked.Count + "개 파일을 휴지통으로 보낼까요?", "합계 " + Fmt.Size(picked.Sum(f => f.Size)),
                picked.Select(f => f.Path + " — " + Fmt.Size(f.Size)).ToList(), "휴지통으로", true, "휴지통을 비우기 전까지는 되살릴 수 있어요.")) return;
            Work.Run(W, "휴지통으로 옮기는 중", () =>
            {
                bool ok = Files.ToRecycleBin(picked.Select(f => f.Path).ToList());
                foreach (var f in picked.Where(f => !File.Exists(f.Path)))
                    History.Add(new HistoryEntry { Kind = "큰 파일", Title = Path.GetFileName(f.Path), Detail = Path.GetDirectoryName(f.Path), Freed = f.Size, ToRecycle = true });
                return ok ? null : "쓰는 중이거나 권한이 없는 파일은 옮기지 못했어요.";
            }, err =>
            {
                S.Space.Biggest.RemoveAll(f => !File.Exists(f.Path));
                if (err != null) Ask.Info("일부는 옮기지 못했어요", err, "warn");
                S.Notify();
            });
        }

        // ───── 중복 파일 ─────
        private FrameworkElement Dups(UIElement head)
        {
            if (S.ScanningDups) return Scanning(head, "같은 내용의 파일을 찾는 중이에요");
            var body = new StackPanel();

            // 찾을 곳
            var opts = new StackPanel();
            opts.Children.Add(U.Bold("찾을 곳", 14));
            var places = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var cands = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("문서", AppPaths.Documents), new KeyValuePair<string, string>("사진", AppPaths.Pictures),
                new KeyValuePair<string, string>("동영상", AppPaths.Videos), new KeyValuePair<string, string>("음악", AppPaths.Music),
                new KeyValuePair<string, string>("다운로드", AppPaths.Downloads), new KeyValuePair<string, string>("바탕화면", AppPaths.Desktop),
            };
            if (S.Info != null)
                foreach (var d in S.Info.Drives.Where(x => !x.IsSystem)) cands.Add(new KeyValuePair<string, string>(d.Letter.TrimEnd(':', '\\') + " 드라이브 전체", d.Letter.TrimEnd('\\') + "\\"));
            foreach (var c in cands)
            {
                if (string.IsNullOrEmpty(c.Value)) continue;
                var path = c.Value;
                var cb = U.Check(_roots.Contains(path), v => { if (v) _roots.Add(path); else _roots.Remove(path); }, c.Key);
                cb.Margin = new Thickness(0, 0, 18, 6);
                places.Children.Add(cb);
            }
            opts.Children.Add(places);
            var row = Columns(Auto, Star(), Auto);
            row.Margin = new Thickness(0, 6, 0, 0);
            row.Children.Add(U.Segments(MinLabels, _minIdx, i => { _minIdx = i; W.Render(); }));
            var go = U.Btn(S.Dups == null ? "중복 파일 찾기" : "다시 찾기", () =>
            {
                var o = new DupFinder.Options { MinSize = MinSizes[_minIdx] };
                o.Roots.AddRange(_roots.Where(Directory.Exists));
                o.Exclude.Add(Path.Combine(AppPaths.User, "AppData"));
                if (o.Roots.Count == 0) { Ask.Info("찾을 곳을 골라 주세요", "문서·사진·다운로드 중 하나 이상을 체크해 주세요."); return; }
                S.ScanDups(o);
            }, "Primary", "search");
            row.Children.Add(At(go, 2));
            opts.Children.Add(row);
            body.Children.Add(U.M(U.Card(opts, 18), 0, 0, 0, 12));

            if (S.Dups == null)
            {
                body.Children.Add(U.Card(U.Empty("m-happy", "같은 파일이 여러 군데 있나 찾아볼까요?",
                    "크기, 앞뒤 일부, 전체 내용 순서로 비교하고 지우기 직전에 한 번 더 확인해요. 지운 사본은 휴지통으로 가요."), 10));
                return Frame(head, body);
            }
            if (S.Dups.Count == 0)
            {
                body.Children.Add(U.Card(U.Empty("m-cheer", "중복 파일이 없어요", "고른 곳에는 같은 내용의 사본이 없어요."), 10));
                return Frame(head, body);
            }

            var kinds = new[] { "전체" }.Concat(S.Dups.Select(g => g.Kind).Distinct().OrderBy(k => k)).ToList();
            if (!kinds.Contains(_dupKind)) _dupKind = "전체";
            var kindBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var k in kinds)
            {
                var kk = k;
                var n = k == "전체" ? S.Dups.Count : S.Dups.Count(g => g.Kind == k);
                var b = U.Btn(k + " " + n, () => { _dupKind = kk; W.Render(); }, _dupKind == k ? "Soft" : "Ghost");
                b.Margin = new Thickness(0, 0, 4, 4);
                kindBar.Children.Add(b);
            }
            body.Children.Add(kindBar);

            var shown = S.Dups.Where(g => _dupKind == "전체" || g.Kind == _dupKind).OrderByDescending(g => g.Waste).Take(300).ToList();
            foreach (var g in shown)
            {
                var card = new StackPanel();
                var h = U.H(Emo.Img(KindEmoji(g.Files[0].Path), 22), U.M(U.T(Path.GetFileName(g.Files[0].Path), 13.5, FontWeights.Bold), 8, 0, 0, 0),
                    U.M(U.Sub(Fmt.Size(g.Size) + " × " + g.Files.Count + "개 · 줄일 수 있는 공간 " + Fmt.Size(g.Waste), 12), 10, 0, 0, 0));
                h.Margin = new Thickness(6, 2, 0, 6);
                card.Children.Add(h);
                foreach (var f in g.Files)
                {
                    var ff = f;
                    var r = Columns(Px(34), Star(), Px(90), Auto);
                    var c = U.Check(f.Checked, v => { ff.Checked = v; W.Render(); });
                    r.Children.Add(c);
                    var info = U.V(U.T(f.Path, 12.5, f.Advice == DupAdvice.Keep ? FontWeights.SemiBold : FontWeights.Normal, null, true),
                        U.M(U.Sub(f.Why, 12), 0, 2, 0, 0));
                    r.Children.Add(At(info, 1));
                    r.Children.Add(At(U.M(AdviceChip(f.Advice), 8, 0, 0, 0), 2));
                    r.Children.Add(At(U.GlyphBtn(Emo.GFolder, () => Shell.ShowInExplorer(ff.Path), "위치 열기", 30), 3));
                    card.Children.Add(U.Row(r, null, 8, () => { c.IsChecked = c.IsChecked != true; }));
                }
                body.Children.Add(U.M(U.Card(card, 8), 0, 0, 0, 10));
            }
            if (S.Dups.Count(g => _dupKind == "전체" || g.Kind == _dupKind) > shown.Count)
                body.Children.Add(U.Sub("가장 큰 300묶음만 보여 드려요. 정리한 뒤 다시 찾으면 나머지가 보여요.", 12));

            var picked = S.Dups.SelectMany(g => g.Files.Where(f => f.Checked)).ToList();
            var left = U.V(U.T("사본 " + picked.Count + "개 골랐어요 · " + Fmt.Size(picked.Sum(f => f.Size)), 15, FontWeights.Bold),
                U.Sub("묶음마다 적어도 하나는 남기고, 지우기 직전에 내용이 같은지 다시 확인해요.", 12));
            var auto = U.Btn("권장대로 고르기", () => { foreach (var g in S.Dups) DupFinder.Advise(g); W.Render(); }, "Pill");
            var none = U.Btn("고르기 취소", () => { foreach (var f in S.Dups.SelectMany(g => g.Files)) f.Checked = false; W.Render(); }, "Ghost");
            var del = U.Btn("사본 휴지통으로", RemoveDups, "Danger", "trash");
            del.IsEnabled = picked.Count > 0;
            return Frame(head, body, Footer(left, auto, none, del));
        }

        private static Border AdviceChip(DupAdvice a)
        {
            switch (a)
            {
                case DupAdvice.Keep: return U.Chip("남김", Theme.Ok, Theme.OkSoft, null, 11);
                case DupAdvice.Delete: return U.Chip("사본", Theme.Warn, Theme.WarnSoft, null, 11);
                case DupAdvice.Caution: return U.Chip("주의", Theme.Danger, Theme.DangerSoft, null, 11);
                default: return U.Chip("백업", Theme.AccentDeep, Theme.AccentSoft, null, 11);
            }
        }

        private void RemoveDups()
        {
            var groups = S.Dups.Where(g => g.Files.Any(f => f.Checked)).ToList();
            var picked = groups.SelectMany(g => g.Files.Where(f => f.Checked)).ToList();
            if (picked.Count == 0) return;
            var allIn = groups.Where(g => g.Files.All(f => f.Checked)).ToList();
            var caution = picked.Where(f => f.Advice == DupAdvice.Caution).ToList();
            var note = "휴지통으로 보내니 되살릴 수 있어요.";
            if (allIn.Count > 0) note = "⚠ 모두 고른 묶음 " + allIn.Count + "개는 건너뛰어요. 하나는 남겨야 해요. " + note;
            if (caution.Count > 0) note = "⚠ 프로그램 폴더 안 파일 " + caution.Count + "개가 들어 있음 — 그 프로그램이 고장 날 수 있음. " + note;
            if (!Ask.Confirm("trash", "사본 " + picked.Count + "개를 휴지통으로 보낼까요?", "합계 " + Fmt.Size(picked.Sum(f => f.Size)),
                picked.Select(f => f.Path).ToList(), "휴지통으로", true, note)) return;
            Work.Run(W, "사본을 휴지통으로 옮기는 중", () =>
            {
                int sk;
                long freed = DupFinder.Remove(groups, null, out sk);
                History.Add(new HistoryEntry { Kind = "중복 파일", Title = "사본 " + (picked.Count - sk) + "개", Detail = sk > 0 ? "내용이 달라졌거나 하나만 남은 " + sk + "개는 건너뜀" : "", Freed = freed, ToRecycle = true });
                return Fmt.Size(freed) + " 확보" + (sk > 0 ? " · " + sk + "개는 건너뜀" : "");
            }, note2 =>
            {
                foreach (var g in S.Dups) g.Files.RemoveAll(f => f.Checked && !File.Exists(f.Path));
                S.Dups.RemoveAll(g => g.Files.Count < 2);
                S.LastNote = "중복 파일 정리 — " + note2;
                Ask.Info("사본을 휴지통으로 옮겼어요", note2, "m-cheer");
                S.Notify();
            });
        }
    }
}
