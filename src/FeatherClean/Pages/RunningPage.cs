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
    /// <summary>
    /// 지금 떠 있는 프로그램 — 뒤에서 몰래 도는 것까지 프로그램별로 묶어 무엇인지·어떻게 켜졌는지 보여 주고,
    /// 지금 끄기 / 다음부터 자동 실행 끄기 / 프로그램 삭제를 한 자리에서 함
    /// </summary>
    public sealed class RunningPage : PageBase
    {
        private string _filter = "all";
        private string _sort = "memory";
        private string _search = "";
        private readonly HashSet<string> _open = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private StackPanel _list;

        public RunningPage(MainWindow w) : base(w) { }
        public override string Id { get { return "running"; } }
        public override string Emoji { get { return "memory"; } }
        public override string Label { get { return "떠 있는 프로그램"; } }
        public override string Badge
        {
            get
            {
                if (S.Running == null) return null;
                int n = S.Running.Count(g => g.Background && (g.Priority == 1 || g.Priority == 2 || g.Tag == Kb.SecurityTag));
                return n > 0 ? n.ToString() : null;
            }
        }

        private bool Match(RunningGroup g)
        {
            switch (_filter)
            {
                case "bg": return g.Background;
                case "remove": return g.Priority == 1 || g.Priority == 2;
                case "security": return g.Tag == Kb.SecurityTag;
                case "auto": return g.AutoStarts.Any(a => a.Enabled);
                default: return true;
            }
        }

        public override FrameworkElement Build()
        {
            var head = U.PageHead("memory", "지금 떠 있는 프로그램",
                "켠 적 없는데 떠 있는 것까지 프로그램별로 묶어 보여 줌. 무엇인지 모르면 역할 설명과 웹 검색으로 확인하고 끄거나 지움",
                U.GlyphBtn(Emo.GRefresh, () => S.RescanRunning(), "다시 보기"));
            if (S.Running == null || S.ScanningRunning)
                return Frame(head, U.Empty("m-search", "떠 있는 프로그램을 살펴보는 중이에요", "메모리·CPU 사용량과 어떻게 켜졌는지 확인함"));

            var body = new StackPanel();
            long mem = S.Running.Sum(g => g.Memory);
            var sum = U.Sub("윈도 기본 프로세스를 뺀 " + S.Running.Count + "개 프로그램 · 메모리 " + Fmt.Size(mem) +
                (S.Info != null && S.Info.RamTotal > 0 ? " (전체 " + Fmt.Size(S.Info.RamTotal) + "의 " + Fmt.Percent((double)mem / S.Info.RamTotal) + ")" : ""), 13);
            sum.Margin = new Thickness(2, 0, 0, 10);
            body.Children.Add(sum);

            var bar = Columns(Star(), Auto);
            var chips = new WrapPanel();
            var filters = new[]
            {
                new[] { "all", "전체", S.Running.Count.ToString() },
                new[] { "bg", "창 없이 뒤에서 도는 것", S.Running.Count(g => g.Background).ToString() },
                new[] { "auto", "켜질 때 자동 실행", S.Running.Count(g => g.AutoStarts.Any(a => a.Enabled)).ToString() },
                new[] { "remove", "지워도 되는 것", S.Running.Count(g => g.Priority == 1 || g.Priority == 2).ToString() },
                new[] { "security", "보안 모듈", S.Running.Count(g => g.Tag == Kb.SecurityTag).ToString() },
            };
            foreach (var f in filters)
            {
                var key = f[0];
                if (f[2] == "0" && key != "all" && key != _filter) continue;
                var b = U.Btn(f[1] + " " + f[2], () => { _filter = key; W.Render(); }, _filter == key ? "Soft" : "Ghost");
                b.Margin = new Thickness(0, 0, 4, 6);
                chips.Children.Add(b);
            }
            bar.Children.Add(chips);
            var right = U.H(SearchBox(_search, "이름 검색", t => { _search = t; FillList(); }, 180));
            var keys = new[] { "memory", "cpu", "name" };
            var sort = U.Segments(new[] { "메모리", "CPU", "이름" }, Array.IndexOf(keys, _sort), i => { _sort = keys[i]; W.Render(); });
            sort.Margin = new Thickness(8, 0, 0, 0);
            right.Children.Add(sort);
            right.VerticalAlignment = VerticalAlignment.Top;
            bar.Children.Add(At(right, 1));
            body.Children.Add(bar);

            _list = new StackPanel();
            body.Children.Add(_list);
            FillList();

            var note = U.Sub("'지금 끄기'는 이번만 끔 — 다음에 켜질 때 다시 뜨지 않게 하려면 '자동 실행 끄기'", 12.5);
            note.VerticalAlignment = VerticalAlignment.Center;
            return Frame(head, body, Footer(note, U.Btn("켜질 때 화면", () => W.Navigate("startup"), "Pill", "rocket")));
        }

        private IEnumerable<RunningGroup> Visible()
        {
            var q = S.Running.Where(Match);
            if (!string.IsNullOrWhiteSpace(_search))
            {
                var s = _search.Trim();
                q = q.Where(g => g.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || g.Publisher.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0
                    || g.Procs.Any(p => p.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            if (_sort == "cpu") return q.OrderByDescending(g => g.Cpu).ThenByDescending(g => g.Memory);
            if (_sort == "name") return q.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase);
            return q.OrderByDescending(g => g.Memory);
        }

        private void FillList()
        {
            if (_list == null) return;
            _list.Children.Clear();
            var items = Visible().ToList();
            if (items.Count == 0) { _list.Children.Add(U.Card(U.Empty("m-sleepy", "맞는 프로그램이 없어요", "거르기나 검색어를 바꿔 보세요"), 6)); return; }
            long max = Math.Max(1, items.Max(g => g.Memory));
            foreach (var g in items) _list.Children.Add(Card(g, max));
        }

        private FrameworkElement Card(RunningGroup g, long maxMem)
        {
            var exe = g.Procs.Select(p => p.Path).FirstOrDefault(p => !string.IsNullOrEmpty(p));
            var top = Columns(Px(44), Star(), Px(150), Auto);
            top.Children.Add(AppIcons.For(exe, 30, "package"));

            var title = U.H(U.T(g.Name, 14.5, FontWeights.Bold),
                g.Priority != 0 ? U.M(U.PriorityChip(g.Priority), 8, 0, 0, 0) : null,
                g.Tag == Kb.SecurityTag ? U.M(U.SecurityChip(), 6, 0, 0, 0) : null,
                U.M(U.Chip(g.HowStarted, Theme.Sub, Theme.Hover, null, 11), 6, 0, 0, 0));
            var meta = string.Join(" · ", new[] { g.Publisher, g.Procs.Count > 1 ? "프로세스 " + g.Procs.Count + "개" : g.Procs[0].Name + ".exe", g.Background ? "창 없음" : "창 있음" }.Where(x => !string.IsNullOrEmpty(x)));
            var info = U.V(title, U.M(U.Sub(meta, 12), 0, 3, 0, 0));
            if (!string.IsNullOrEmpty(g.Role))
                info.Children.Add(U.M(U.T(g.Role + (string.IsNullOrEmpty(g.Impact) ? "" : "  →  " + g.Impact), 12.5, null, Theme.B(g.Impact.StartsWith("⚠") ? Theme.Warn : Theme.Ink), true), 0, 4, 0, 0));
            else
                info.Children.Add(U.M(U.Sub("판단 규칙에 없는 프로그램 — 모르면 '웹 검색'으로 확인", 12.5), 0, 4, 0, 0));
            top.Children.Add(At(info, 1));

            var usage = new StackPanel { Margin = new Thickness(12, 2, 12, 0) };
            var mt = U.T(Fmt.Size(g.Memory), 14, FontWeights.Bold);
            mt.HorizontalAlignment = HorizontalAlignment.Right;
            usage.Children.Add(mt);
            usage.Children.Add(U.M(U.Bar((double)g.Memory / maxMem, g.Memory > 1024L * 1024 * 1024 ? Theme.Warn : Theme.Accent, 6), 0, 5, 0, 4));
            var ct = U.Sub("CPU " + Fmt.Percent(g.Cpu), 12);
            ct.HorizontalAlignment = HorizontalAlignment.Right;
            usage.Children.Add(ct);
            top.Children.Add(At(usage, 2));

            bool open = _open.Contains(g.Name);
            top.Children.Add(At(U.GlyphBtn(open ? Emo.GChevronDown : Emo.GChevronRight, () => { if (!_open.Remove(g.Name)) _open.Add(g.Name); W.Render(); }, "프로세스 보기", 30), 3));

            var v = new StackPanel();
            v.Children.Add(top);

            var acts = new WrapPanel { Margin = new Thickness(44, 10, 0, 0) };
            Action<Button> add = b => { b.FontSize = 12.5; b.Padding = new Thickness(12, 5, 12, 5); b.Margin = new Thickness(0, 0, 6, 0); acts.Children.Add(b); };
            add(U.Btn("지금 끄기", () => StopNow(g), "Pill", "stop"));
            var autos = g.AutoStarts.Where(a => a.Enabled).ToList();
            if (autos.Count > 0) add(U.Btn("자동 실행 끄기" + (autos.Count > 1 ? " (" + autos.Count + ")" : ""), () => AutoOff(g, autos), "Pill", "zzz"));
            if (g.Owner != null) add(U.Btn("프로그램 삭제", () => UninstallDialog.ConfirmAndRun(W, new List<InstalledApp> { g.Owner }), "Pill", "trash"));
            add(U.Btn("웹 검색", () => Shell.WebSearch(g.Name + " " + (g.Procs.Count > 0 ? g.Procs[0].Name + ".exe" : "") + " 무엇"), "Ghost", "globe"));
            if (!string.IsNullOrEmpty(exe)) add(U.Btn("위치 열기", () => Shell.ShowInExplorer(exe), "Ghost", "openfolder"));
            v.Children.Add(acts);

            if (open)
            {
                var p = new StackPanel { Margin = new Thickness(44, 10, 0, 0) };
                foreach (var pr in g.Procs.OrderByDescending(x => x.Memory))
                {
                    var r = Columns(Px(190), Star(), Px(80), Px(60));
                    r.Margin = new Thickness(0, 2, 0, 2);
                    r.Children.Add(U.T(pr.Name + ".exe" + (pr.Service != null ? " (서비스 " + pr.Service + ")" : ""), 12.5, FontWeights.SemiBold));
                    var path = U.Sub(pr.Path, 12);
                    path.TextTrimming = TextTrimming.CharacterEllipsis;
                    path.ToolTip = pr.Path;
                    r.Children.Add(At(path, 1));
                    var m = U.Sub(Fmt.Size(pr.Memory), 12); m.HorizontalAlignment = HorizontalAlignment.Right;
                    r.Children.Add(At(m, 2));
                    var c = U.Sub(Fmt.Percent(pr.Cpu), 12); c.HorizontalAlignment = HorizontalAlignment.Right;
                    r.Children.Add(At(c, 3));
                    p.Children.Add(r);
                }
                foreach (var a in g.AutoStarts)
                    p.Children.Add(U.M(U.Sub("자동 실행 등록: " + a.KindLabel + " · " + a.Name + (a.Enabled ? "" : " (꺼짐)") + " · " + a.Location, 12, true), 0, 6, 0, 0));
                v.Children.Add(p);
            }
            var card = U.Card(v, 16);
            card.Margin = new Thickness(0, 0, 0, 10);
            return card;
        }

        private void StopNow(RunningGroup g)
        {
            bool svc = g.Procs.Any(p => p.Service != null);
            if (svc && !Env.IsAdmin && !W.NeedAdmin("서비스 멈추기")) return;
            var items = g.Procs.Select(p => p.Name + ".exe" + (p.Service != null ? " (서비스)" : "") + " — " + Fmt.Size(p.Memory)).ToList();
            if (!Ask.Confirm("stop", g.Name + "을(를) 지금 끌까요?", "저장하지 않은 작업이 있으면 먼저 저장해 주세요", items, "끄기", false,
                g.AutoStarts.Any(a => a.Enabled) ? "이번만 끔 — PC를 다시 켜면 또 뜸. 계속 끄려면 '자동 실행 끄기'도 눌러 주세요" : null)) return;
            Work.Run(W, "끄는 중", () =>
            {
                var errs = RunningScanner.Stop(g);
                History.Add(new HistoryEntry { Kind = "지금 끄기", Title = g.Name, Detail = errs.Count == 0 ? "프로세스 " + g.Procs.Count + "개" : string.Join(" / ", errs) });
                return errs.Count == 0 ? null : string.Join("\n", errs);
            }, err =>
            {
                if (err != null) Ask.Info("일부는 끄지 못했어요", err, "warn");
                S.RescanRunning();
            });
        }

        private void AutoOff(RunningGroup g, List<StartupItem> autos)
        {
            if (autos.Any(a => a.NeedsAdmin) && !Env.IsAdmin)
            {
                var mine = autos.Where(a => !a.NeedsAdmin).ToList();
                if (mine.Count == 0) { W.NeedAdmin("모든 사용자용 시작 등록·서비스 끄기"); return; }
                autos = mine;
            }
            var items = autos.Select(a => a.KindLabel + " · " + a.Name).ToList();
            if (!Ask.Confirm("zzz", "다음부터 자동으로 켜지지 않게 할까요?", "등록은 지우지 않고 꺼 둠 — '켜질 때' 화면이나 '기록'에서 다시 켤 수 있음", items, "자동 실행 끄기")) return;
            var errs = new List<string>();
            foreach (var a in autos)
            {
                var err = StartupScanner.SetEnabled(a, false);
                if (err == null) History.Add(new HistoryEntry { Kind = "켜질 때 끄기", Title = a.Name, Detail = a.KindLabel, Undo = UndoKind.StartupOn, UndoData = a.Key });
                else errs.Add(a.Name + ": " + err);
            }
            if (errs.Count > 0) Ask.Info("일부는 끄지 못했어요", string.Join("\n", errs), "warn");
            S.LastNote = g.Name + " — 다음부터 자동으로 켜지지 않음";
            S.Notify();
        }
    }
}
