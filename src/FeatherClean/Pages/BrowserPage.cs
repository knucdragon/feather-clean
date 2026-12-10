using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>브라우저 정리 — 쿠키(로그인 유지할 사이트만 남기기)와 확장 프로그램 점검</summary>
    public sealed class BrowserPage : PageBase
    {
        public static int Tab; // 0 쿠키, 1 확장 프로그램
        private string _search = "";
        private string _extFilter = "look";
        private StackPanel _list;
        private TextBlock _sumText;
        private Button _goBtn;
        private bool _cookieAsked;

        public BrowserPage(MainWindow w) : base(w) { }
        public override string Id { get { return "browser"; } }
        public override string Emoji { get { return "globe"; } }
        public override string Label { get { return "브라우저 정리"; } }
        public override string Tip { get { return "쿠키와 확장 프로그램을 정리해요"; } }

        public override string Badge
        {
            get
            {
                if (S.Extensions == null) return null;
                int n = S.Extensions.Count(e => e.Level == 0);
                return n > 0 ? n.ToString() : null;
            }
        }

        public override void Refresh()
        {
            if (Tab == 0) S.RescanCookies(); else S.RescanExtensions();
        }

        public override FrameworkElement Build()
        {
            var seg = U.Segments(new[] { "쿠키", "확장 프로그램" }, Tab, i => { Tab = i; _search = ""; ResetScroll(); W.Render(); });
            var tools = HeadTools(seg, U.GlyphBtn(Emo.GRefresh, Refresh, "다시 읽기 (F5)"));
            var head = U.PageHead("globe", "브라우저 정리",
                Tab == 0 ? "사이트가 남긴 쿠키를 정리해요. 로그인을 유지할 사이트만 남기고 나머지를 지워요. 크롬·엣지·웨일·브레이브·파이어폭스를 함께 봐요."
                         : "브라우저에 설치된 확장 프로그램을 점검해요. 검색 엔진을 바꾸는 광고형, 꺼 둔 채 남은 것, 오래 안 쓴 것을 골라 드려요.", tools);
            return Tab == 0 ? Cookies(head) : Extensions(head);
        }

        // ───────────────────────── 쿠키 ─────────────────────────
        private FrameworkElement Cookies(FrameworkElement head)
        {
            if (!_cookieAsked && S.Cookies == null && !S.ScanningCookies && !S.Demo) { _cookieAsked = true; S.RescanCookies(); }
            if (S.Cookies == null || S.ScanningCookies)
                return Frame(head, U.Empty("m-search", "쿠키를 읽는 중이에요", "브라우저마다 사이트별 쿠키 수를 세요."));
            var r = S.Cookies;
            var body = new StackPanel();

            // 브라우저별 상태 — 열려 있어서 못 읽은 것은 닫고 다시 읽기
            var open = r.Sources.Where(s => s.Error != null && BrowserOpenError(s)).Select(s => s.Profile.Process).Distinct().ToList();
            var srcLine = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var s in r.Sources)
            {
                var text = s.Error == null ? s.Profile.Label + " " + Fmt.Count(s.Count) + "개" : s.Error.StartsWith(s.Profile.BrowserName) ? s.Error : s.Profile.Label + " — " + s.Error;
                srcLine.Children.Add(U.M(U.Chip(text, s.Error == null ? Theme.Sub : Theme.Warn, s.Error == null ? Theme.Hover : Theme.WarnSoft, s.Error == null ? "globe" : "warn", 11.5), 0, 0, 6, 6));
            }
            if (r.Sources.Count == 0) srcLine.Children.Add(U.Sub("쿠키를 읽을 브라우저가 없어요.", 12.5));
            body.Children.Add(srcLine);
            if (open.Count > 0)
            {
                var names = string.Join("·", open.Select(Browsers.Friendly));
                body.Children.Add(U.M(U.Banner("warn", names + " 창이 열려 있으면 쿠키를 읽고 지울 수 없어요. 닫아도 열린 탭은 다음에 다시 열 수 있어요.", Theme.Warn, Theme.WarnSoft,
                    U.Btn("닫고 다시 읽기", () => CloseAndRescan(open), "Soft")), 0, 0, 0, 10));
            }

            if (r.Sites.Count == 0)
            {
                body.Children.Add(U.Card(U.Empty("m-cheer", "정리할 쿠키가 없어요", "읽은 브라우저에는 쿠키가 거의 없어요."), 10));
                return Frame(head, body);
            }

            var search = SearchBox(_search, "사이트 검색", t => { _search = t; FillCookies(); }, 220);
            var info = U.Sub("'로그인 유지'를 켠 사이트는 그대로 남아요. 나머지 사이트는 다음에 들어갈 때 다시 로그인하면 돼요.", 12.5, true);
            body.Children.Add(FilterRow(new WrapPanel { Children = { info } }, search));
            _list = new StackPanel();
            body.Children.Add(U.Card(_list, 6));
            FillCookies();

            _sumText = U.T("", 15, FontWeights.Bold);
            var left = U.V(_sumText, U.Sub("지우기 전에 쿠키 파일을 백업해 두고, '기록·설정'에서 되돌릴 수 있어요.", 12));
            _goBtn = U.Btn("나머지 쿠키 지우기", CleanCookies, "Danger", "trash");
            UpdateCookieSum();
            return Frame(head, body, Footer(left, _goBtn));
        }

        private static bool BrowserOpenError(CookieSource s) { return s.Error.Contains("열려 있"); }

        private void FillCookies()
        {
            if (_list == null || S.Cookies == null) return;
            _list.Children.Clear();
            var q = S.Cookies.Sites.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(_search)) q = q.Where(s => s.Site.IndexOf(_search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
            var items = q.Take(400).ToList();
            if (items.Count == 0) { _list.Children.Add(U.Empty("m-sleepy", "맞는 사이트가 없어요", "검색어를 바꿔 보세요.")); return; }
            bool headKeep = false, headRest = false;
            foreach (var s in items)
            {
                if (s.Keep && !headKeep) { headKeep = true; _list.Children.Add(Head("로그인 유지 · " + S.Cookies.Sites.Count(x => x.Keep) + "곳")); }
                if (!s.Keep && !headRest) { headRest = true; _list.Children.Add(Head("지울 사이트 · " + S.Cookies.Sites.Count(x => !x.Keep) + "곳")); }
                _list.Children.Add(CookieRow(s));
            }
            if (q.Count() > items.Count) _list.Children.Add(U.M(U.Sub("… 외 " + (q.Count() - items.Count) + "곳 (검색해서 찾아보세요)", 12.5), 14, 8, 0, 8));
        }

        private TextBlock Head(string text)
        {
            var h = U.T(text, 12.5, FontWeights.Bold, Theme.B(Theme.Sub));
            h.Margin = new Thickness(14, _list.Children.Count == 0 ? 8 : 16, 0, 2);
            return h;
        }

        private FrameworkElement CookieRow(CookieSite s)
        {
            var g = Columns(Px(44), Star(), Px(90), Auto);
            var ic = Emo.Img(s.Keep ? "lock" : "globe", 24);
            ic.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(ic);
            var info = U.V(U.T(s.Site, 14, FontWeights.SemiBold), U.M(U.Sub(string.Join(" · ", s.Browsers.OrderBy(x => x)), 12), 0, 3, 0, 0));
            g.Children.Add(At(info, 1));
            var cnt = U.T("쿠키 " + Fmt.Count(s.Count) + "개", 12.5, FontWeights.SemiBold, Theme.B(Theme.Sub));
            cnt.HorizontalAlignment = HorizontalAlignment.Right;
            cnt.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(At(cnt, 2));
            var sw = U.Switch("로그인 유지", s.Keep, v =>
            {
                s.Keep = v;
                CookieCleaner.SetKeep(s.Site, v);
                UpdateCookieSum();
            });
            sw.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(At(sw, 3));
            return U.Row(g, null, 10);
        }

        private void UpdateCookieSum()
        {
            if (_sumText == null || S.Cookies == null) return;
            var del = S.Cookies.Sites.Where(x => !x.Keep).ToList();
            _sumText.Text = del.Count == 0 ? "지울 쿠키가 없어요" : "사이트 " + del.Count + "곳의 쿠키 " + Fmt.Count(del.Sum(x => x.Count)) + "개를 지워요";
            if (_goBtn != null) _goBtn.IsEnabled = del.Count > 0;
        }

        private void CloseAndRescan(List<string> procs)
        {
            int left = 0;
            if (!S.Demo) Work.Run(W, "브라우저를 닫는 중", () => { left = Browsers.Close(procs); return null; }, null);
            if (left > 0) Ask.Info("아직 열려 있는 브라우저가 있어요", "저장하지 않은 내용이 있는지 확인하고 직접 닫아 주세요.", "warn");
            S.RescanCookies();
        }

        private void CleanCookies()
        {
            var r = S.Cookies;
            if (r == null) return;
            var del = r.Sites.Where(x => !x.Keep).ToList();
            if (del.Count == 0) return;
            // 저장해 둔 '로그인 유지' 목록 전체를 씀 — 읽은 뒤에 새로 생긴 쿠키도 남길 사이트면 남게
            var keepSet = CookieCleaner.KeepList();
            foreach (var x in r.Sites.Where(x => x.Keep)) keepSet.Add(x.Site);
            // 쿠키를 읽은 프로필만 정리 (읽지 못한 브라우저는 건너뜀)
            var targets = r.Sources.Where(s => s.Error == null && s.Count > 0).Select(s => s.Profile).ToList();
            if (targets.Count == 0) return;
            var kept = r.Sites.Where(x => x.Keep).Select(x => x.Site).ToList();
            if (!Ask.Confirm("trash", "사이트 " + del.Count + "곳의 쿠키를 지울까요?", "로그인 유지: " + (kept.Count == 0 ? "없음" : string.Join(", ", kept.Take(8)) + (kept.Count > 8 ? " 외 " + (kept.Count - 8) + "곳" : "")),
                    del.Take(12).Select(x => x.Site + " — " + Fmt.Count(x.Count) + "개").ToList(), "지우기", true,
                    "대상 브라우저: " + string.Join(", ", targets.Select(t => t.Label)) + ". 지우기 전에 쿠키 파일을 백업해요.")) return;

            var procs = targets.Select(t => t.Process).Distinct().ToList();
            var open = S.Demo ? new List<string>() : Browsers.Open(procs);
            if (open.Count > 0)
            {
                if (!Ask.Confirm("globe", "브라우저를 닫을까요?", string.Join("·", open) + " 창이 열려 있으면 쿠키를 지울 수 없어요.", null, "닫고 계속", false,
                        "닫아도 열린 탭은 다음에 브라우저를 켤 때 되살릴 수 있어요.")) return;
                int left = 0;
                Work.Run(W, "브라우저를 닫는 중", () => { left = Browsers.Close(procs); return null; }, null);
                if (left > 0) { Ask.Info("아직 열려 있는 브라우저가 있어요", "저장하지 않은 내용이 있는지 확인하고 직접 닫은 뒤 다시 눌러 주세요.", "warn"); return; }
            }

            int total = 0;
            var errs = new List<string>();
            Work.Run(W, "쿠키를 지우는 중", () =>
            {
                foreach (var p in targets)
                {
                    string err = null, bak = null;
                    int n = S.Demo ? (int)Math.Min(int.MaxValue, del.Sum(x => x.Count)) : CookieCleaner.Clean(p, keepSet, out err, out bak);
                    total += n;
                    if (err != null) errs.Add(p.Label + ": " + err);
                    if (bak != null && err == null && n > 0)
                    {
                        History.Add(new HistoryEntry { Kind = "쿠키 정리", Title = p.Label + " 쿠키 " + Fmt.Count(n) + "개 지움", Detail = "로그인 유지 " + kept.Count + "곳은 남김", Undo = UndoKind.CookieRestore, UndoData = bak });
                    }
                }
                return null;
            }, null);
            S.LastNote = "쿠키 " + Fmt.Count(total) + "개를 지웠어요. 로그인 유지 사이트 " + kept.Count + "곳은 그대로예요.";
            if (errs.Count > 0) Ask.Info("일부는 지우지 못했어요", string.Join("\n", errs), "warn");
            else Ask.Info("쿠키를 정리했어요", "쿠키 " + Fmt.Count(total) + "개를 지웠어요. 브라우저를 다시 켜면 로그인 유지 사이트는 그대로예요.", "check");
            S.Cookies = null;
            S.RescanCookies();
        }

        // ───────────────────────── 확장 프로그램 ─────────────────────────
        private static readonly string[][] ExtFilters =
        {
            new[] { "look", "살펴볼 것", "광고형일 수 있는 것, 꺼 둔 것, 오래 안 쓴 것" }, new[] { "all", "전체" }, new[] { "off", "꺼 둔 것" }, new[] { "managed", "회사·기본", "회사가 설치했거나 브라우저 기본으로 들어 있는 것" },
        };

        private static bool MatchExt(BrowserExtension e, string f)
        {
            switch (f)
            {
                case "look": return e.Level <= 1;
                case "off": return !e.Enabled;
                case "managed": return e.Level == 3;
                default: return true;
            }
        }

        private FrameworkElement Extensions(FrameworkElement head)
        {
            if (S.Extensions == null || S.ScanningExtensions)
                return Frame(head, U.Empty("m-search", "확장 프로그램을 읽는 중이에요", "브라우저마다 프로필별로 확인해요."));
            var body = new StackPanel();
            if (S.Extensions.Count == 0)
            {
                body.Children.Add(U.Card(U.Empty("m-cheer", "설치된 확장 프로그램이 없어요", "크롬·엣지·웨일·브레이브·파이어폭스를 확인했어요."), 10));
                return Frame(head, body);
            }
            if (!S.Extensions.Any(e => MatchExt(e, _extFilter))) _extFilter = "all";
            body.Children.Add(FilterRow(FilterChips(ExtFilters, _extFilter, k => S.Extensions.Count(e => MatchExt(e, k)), k => { _extFilter = k; W.Render(); }), null));
            _list = new StackPanel();
            body.Children.Add(U.Card(_list, 6));
            var items = S.Extensions.Where(e => MatchExt(e, _extFilter)).OrderBy(e => e.Level).ThenBy(e => e.Profile.Label).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            string lastProfile = null;
            foreach (var e in items.OrderBy(e => e.Profile.Label).ThenBy(e => e.Level).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                if (e.Profile.Label != lastProfile)
                {
                    lastProfile = e.Profile.Label;
                    _list.Children.Add(Head(lastProfile + " · " + items.Count(x => x.Profile.Label == lastProfile) + "개"));
                }
                _list.Children.Add(ExtRow(e));
            }
            int ad = S.Extensions.Count(e => e.Level == 0), look = S.Extensions.Count(e => e.Level == 1);
            var left = U.V(U.T("확장 프로그램 " + S.Extensions.Count + "개 · 살펴볼 것 " + (ad + look) + "개", 15, FontWeights.Bold),
                U.Sub("'확장 화면 열기'를 누르면 그 브라우저의 확장 화면이 열려요. 거기서 '삭제'를 누르면 브라우저가 깨끗하게 지워요.", 12));
            return Frame(head, body, Footer(left));
        }

        private FrameworkElement ExtRow(BrowserExtension e)
        {
            var g = Columns(Px(44), Star(), Auto);
            g.Children.Add(ExtIcon(e));
            var chips = new List<UIElement> { U.T(e.Name, 14, FontWeights.SemiBold) };
            if (e.Level == 0) chips.Add(U.M(U.Chip("광고형일 수 있음", Theme.Danger, Theme.DangerSoft, "warn", 11), 8, 0, 0, 0));
            if (!e.Enabled) chips.Add(U.M(U.Chip("꺼져 있음", Theme.Sub, Theme.Hover, null, 11), 6, 0, 0, 0));
            if (e.ByPolicy) chips.Add(U.M(U.Chip("회사에서 설치", Theme.Sub, Theme.Hover, "office", 11), 6, 0, 0, 0));
            else if (e.ByDefault) chips.Add(U.M(U.Chip("기본 설치", Theme.Sub, Theme.Hover, null, 11), 6, 0, 0, 0));
            if (e.AllSites && !e.ByPolicy) chips.Add(U.M(U.Chip("모든 사이트 접근", Theme.Warn, Theme.WarnSoft, null, 11), 6, 0, 0, 0));
            var title = U.H(chips.ToArray());
            var meta = string.Join(" · ", new[] { string.IsNullOrEmpty(e.Version) ? null : "v" + e.Version, e.Installed == DateTime.MinValue ? null : Fmt.Date(e.Installed) + " 설치",
                e.LastActivity == DateTime.MinValue ? null : "마지막 사용 흔적 " + Fmt.Date(e.LastActivity) }.Where(x => x != null));
            var info = U.V(title, U.M(U.Sub(meta, 12), 0, 3, 0, 0));
            if (!string.IsNullOrEmpty(e.Description))
            {
                var d = U.Sub(e.Description, 12.5);
                d.TextTrimming = TextTrimming.CharacterEllipsis;
                d.ToolTip = e.Description;
                info.Children.Add(U.M(d, 0, 2, 0, 0));
            }
            var reasons = e.Reasons;
            if (reasons.Count > 0) info.Children.Add(U.Explain(null, (e.Level == 0 ? "⚠ " : "") + string.Join(" ", reasons)));
            else if (e.ByPolicy) info.Children.Add(U.Explain(null, "회사가 관리하는 확장이라 지울 수 없어요."));
            else if (e.AllSites) info.Children.Add(U.Explain(null, "모든 사이트의 내용을 읽고 바꿀 수 있어요. 직접 설치해 쓰는 것이면 괜찮아요."));
            g.Children.Add(At(info, 1));
            var acts = U.H(U.GlyphBtn(Emo.GGlobe, () => Shell.WebSearch(e.Name + " 확장 프로그램"), "웹 검색", 30));
            if (!e.ByPolicy)
            {
                var open = U.Btn("확장 화면 열기", () =>
                {
                    var err = S.Demo ? null : ExtensionScanner.OpenManager(e);
                    if (err != null) Ask.Info("브라우저를 열지 못했어요", err, "warn");
                }, "Pill", null, e.Profile.BrowserName + "의 확장 화면에서 '삭제'를 눌러 지워요");
                open.FontSize = 12;
                open.Padding = new Thickness(12, 5, 12, 5);
                open.Margin = new Thickness(4, 0, 0, 0);
                acts.Children.Add(open);
            }
            acts.HorizontalAlignment = HorizontalAlignment.Right;
            acts.Margin = new Thickness(12, 0, 0, 0);
            g.Children.Add(At(acts, 2));
            return U.Row(g, null, 12);
        }

        private static FrameworkElement ExtIcon(BrowserExtension e)
        {
            if (e.Icon != null)
            {
                try
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.DecodePixelWidth = 56;
                    bi.UriSource = new Uri(e.Icon);
                    bi.EndInit();
                    bi.Freeze();
                    var im = new Image { Source = bi, Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Left };
                    RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
                    return im;
                }
                catch { }
            }
            var em = Emo.Img("puzzle", 26);
            em.HorizontalAlignment = HorizontalAlignment.Left;
            return em;
        }
    }
}
