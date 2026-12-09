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
    /// <summary>켜질 때 — 시작프로그램·시작 폴더·스토어 앱·예약 작업·서비스를 한 목록에서 켜고 끔 (끄기는 되돌릴 수 있게)</summary>
    public sealed class StartupPage : PageBase
    {
        private string _filter = "all";
        private string _search = "";
        private StackPanel _list;

        public StartupPage(MainWindow w) : base(w) { }
        public override string Id { get { return "startup"; } }
        public override string Emoji { get { return "rocket"; } }
        public override string Label { get { return "켜질 때"; } }
        public override string Badge { get { return S.Startups == null || S.StartupRecommended == 0 ? null : S.StartupRecommended.ToString(); } }

        private static bool IsApp(StartupItem s) { return s.Kind == StartupKind.Run || s.Kind == StartupKind.Folder || s.Kind == StartupKind.StoreApp; }

        private bool Match(StartupItem s)
        {
            switch (_filter)
            {
                case "apps": return IsApp(s);
                case "recommend": return s.Enabled && (s.Priority == 1 || s.Priority == 2);
                case "leftover": return s.Priority == 1;
                case "task": return s.Kind == StartupKind.Task;
                case "service": return s.Kind == StartupKind.Service;
                case "off": return !s.Enabled;
                default: return true;
            }
        }

        public override FrameworkElement Build()
        {
            var head = U.PageHead("rocket", "켜질 때", "PC를 켤 때 같이 뜨는 것. 끄기는 등록을 지우지 않고 멈춰만 둬서 언제든 다시 켤 수 있음",
                U.GlyphBtn(Emo.GRefresh, () => S.RescanStartup(), "다시 검사"));
            if (S.Startups == null || S.ScanningStartup)
                return Frame(head, U.Empty("m-search", "켜질 때 뜨는 것을 찾는 중이에요", "시작프로그램·예약 작업·서비스를 확인함"));

            var body = new StackPanel();
            if (!Env.IsAdmin && S.Startups.Any(x => x.NeedsAdmin && x.Enabled && (x.Priority == 1 || x.Priority == 2)))
                body.Children.Add(U.Banner("key", "모든 사용자용 항목·서비스는 관리자 권한이 있어야 바꿀 수 있어요", Theme.Sub, Theme.Hover,
                    U.Btn("관리자 권한으로 열기", () => W.NeedAdmin("모든 사용자용 시작 항목 바꾸기"), "Soft")));

            var bar = Columns(Star(), Auto);
            var chips = new WrapPanel();
            var filters = new[]
            {
                new[] { "all", "전체" }, new[] { "apps", "시작프로그램" }, new[] { "recommend", "끄기 권장" }, new[] { "leftover", "잔재" },
                new[] { "task", "예약 작업" }, new[] { "service", "서비스" }, new[] { "off", "꺼 둔 것" },
            };
            var saved = _filter;
            foreach (var f in filters)
            {
                var key = f[0];
                _filter = key;
                int n = S.Startups.Count(Match);
                _filter = saved;
                if (n == 0 && key != "all" && key != saved) continue;
                var b = U.Btn(f[1] + " " + n, () => { _filter = key; W.Render(); }, saved == key ? "Soft" : "Ghost");
                b.Margin = new Thickness(0, 0, 4, 6);
                chips.Children.Add(b);
            }
            bar.Children.Add(chips);
            var right = U.H(SearchBox(_search, "이름·회사 검색", t => { _search = t; FillList(); }, 190),
                U.M(U.Switch("프로그램별로 묶기", Settings.GroupStartup, v => { Settings.GroupStartup = v; W.Render(); }), 12, 0, 0, 0));
            right.VerticalAlignment = VerticalAlignment.Top;
            bar.Children.Add(At(right, 1));
            body.Children.Add(bar);

            _list = new StackPanel();
            body.Children.Add(_list);
            FillList();

            var todo = S.Startups.Where(x => x.Enabled && x.Priority == 2 && (Env.IsAdmin || !x.NeedsAdmin)).ToList();
            var left = U.V(U.T("켜짐 " + S.StartupOn + "개 · 끄기 권장 " + todo.Count + "개", 15, FontWeights.Bold),
                U.Sub("예약 작업·서비스는 자세히 아는 경우에만 바꾸는 걸 권함", 12));
            var go = U.Btn("권장대로 끄기", () => ApplyRecommended(todo), "Primary", "sparkles");
            go.IsEnabled = todo.Count > 0;
            return Frame(head, body, Footer(left, go));
        }

        private IEnumerable<StartupItem> Visible()
        {
            var q = S.Startups.Where(Match);
            // '전체'에서는 서비스가 너무 많으니 판단 규칙에 걸린 것만 보여 줌
            if (_filter == "all") q = q.Where(x => x.Kind != StartupKind.Service || x.Priority != 0);
            if (!string.IsNullOrWhiteSpace(_search))
            {
                var s = _search.Trim();
                q = q.Where(x => x.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || x.Publisher.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0
                    || x.Owner.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || x.Command.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return q;
        }

        private static int Rank(int p) { return p == 1 ? 0 : p == 2 ? 1 : p == 3 ? 2 : p == 0 ? 3 : 4; }

        private void FillList()
        {
            if (_list == null) return;
            _list.Children.Clear();
            var items = Visible().ToList();
            if (items.Count == 0) { _list.Children.Add(U.Card(U.Empty("m-sleepy", "맞는 항목이 없어요", "거르기나 검색어를 바꿔 보세요"), 6)); return; }
            if (Settings.GroupStartup)
            {
                var groups = items.GroupBy(x => string.IsNullOrEmpty(x.Owner) ? x.Name : x.Owner, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g.Min(x => Rank(x.Priority))).ThenByDescending(g => g.Count(x => x.Enabled)).ThenBy(g => g.Key);
                foreach (var g in groups)
                {
                    var list = g.OrderBy(x => Rank(x.Priority)).ThenBy(x => x.Kind).ToList();
                    var h = U.H(U.T(g.Key, 13.5, FontWeights.Bold), U.M(U.Sub(list.Count(x => x.Enabled) + "/" + list.Count + " 켜짐", 12), 8, 0, 0, 0));
                    h.Margin = new Thickness(4, 16, 0, 6);
                    _list.Children.Add(h);
                    var card = new StackPanel();
                    foreach (var x in list) card.Children.Add(Row(x));
                    _list.Children.Add(U.Card(card, 6));
                }
            }
            else
            {
                var card = new StackPanel();
                foreach (var x in items.OrderBy(x => Rank(x.Priority)).ThenBy(x => x.Kind).ThenBy(x => x.Name)) card.Children.Add(Row(x));
                _list.Children.Add(U.M(U.Card(card, 6), 0, 4, 0, 0));
            }
        }

        private FrameworkElement Row(StartupItem x)
        {
            var g = Columns(Px(58), Px(42), Star(), Auto);
            var sw = U.Switch(null, x.Enabled, v => Toggle(x, v));
            sw.IsEnabled = !x.Missing || x.Enabled;
            sw.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(sw);
            g.Children.Add(At(AppIcons.For(x.Missing ? null : x.ExePath, 28, x.Kind == StartupKind.Service ? "gear" : x.Kind == StartupKind.Task ? "clock" : "rocket"), 1));
            var title = U.H(U.T(x.Name, 14, FontWeights.SemiBold, Theme.B(x.Enabled ? Theme.Ink : Theme.Sub)),
                x.Priority != 0 ? U.M(U.PriorityChip(x.Priority, true), 8, 0, 0, 0) : null,
                U.M(U.Chip(x.KindLabel, Theme.Sub, Theme.Hover, null, 11), 6, 0, 0, 0),
                x.Tag == Kb.SecurityTag ? U.M(U.SecurityChip(), 6, 0, 0, 0) : null,
                x.NeedsAdmin ? U.M(U.AdminChip(), 6, 0, 0, 0) : null,
                x.Running ? U.M(U.Chip("실행 중", Theme.Ok, Theme.OkSoft, null, 11), 6, 0, 0, 0) : null);
            var info = U.V(title);
            if (!string.IsNullOrEmpty(x.Role))
                info.Children.Add(U.M(U.T(x.Role + (string.IsNullOrEmpty(x.Impact) ? "" : "  →  " + x.Impact), 12.5, null, Theme.B(x.Impact.StartsWith("⚠") ? Theme.Warn : Theme.Ink), true), 0, 4, 0, 0));
            var meta = string.Join(" · ", new[] { x.Publisher, x.Trigger, x.Location }.Where(s => !string.IsNullOrEmpty(s)));
            var m = U.Sub(meta, 12);
            m.TextTrimming = TextTrimming.CharacterEllipsis;
            m.ToolTip = string.IsNullOrEmpty(x.Command) ? meta : x.Command;
            info.Children.Add(U.M(m, 0, 3, 0, 0));
            g.Children.Add(At(info, 2));

            var acts = U.H(U.GlyphBtn(Emo.GGlobe, () => Shell.WebSearch(x.Name + " " + Path.GetFileName(x.ExePath) + " 시작프로그램"), "웹 검색", 30),
                !x.Missing && !string.IsNullOrEmpty(x.ExePath) ? U.GlyphBtn(Emo.GFolder, () => Shell.ShowInExplorer(x.ExePath), "위치 열기", 30) : null);
            if (x.Priority == 1 && x.Kind != StartupKind.Service && x.Kind != StartupKind.StoreApp)
            {
                var del = U.Btn("삭제", () => DeleteLeftover(x), "Pill");
                del.FontSize = 12;
                del.Padding = new Thickness(12, 5, 12, 5);
                del.Margin = new Thickness(4, 0, 0, 0);
                acts.Children.Add(del);
            }
            acts.Margin = new Thickness(8, 0, 0, 0);
            g.Children.Add(At(acts, 3));
            return U.Row(g, null, 10);
        }

        private bool CanChange(StartupItem x)
        {
            if (x.NeedsAdmin && !Env.IsAdmin) { W.NeedAdmin(x.Kind == StartupKind.Service ? "서비스 시작 방식 바꾸기" : "모든 사용자용 시작 항목 바꾸기"); return false; }
            return true;
        }

        private void Toggle(StartupItem x, bool on)
        {
            if (on == x.Enabled) return;
            if (!CanChange(x)) { W.Render(); return; }
            if (!on && (x.Priority == 9 || x.Impact.StartsWith("⚠")))
            {
                if (!Ask.Confirm("warn", x.Name + "을(를) 끌까요?", string.IsNullOrEmpty(x.Impact) ? "유지를 권하는 항목임" : x.Impact.TrimStart('⚠', ' '), null, "그래도 끄기", true)) { W.Render(); return; }
            }
            var err = StartupScanner.SetEnabled(x, on);
            if (err != null) { Ask.Info("바꾸지 못했어요", x.Name + ": " + err, "warn"); W.Render(); return; }
            History.Add(on
                ? new HistoryEntry { Kind = "켜질 때 켜기", Title = x.Name, Detail = x.KindLabel }
                : new HistoryEntry { Kind = "켜질 때 끄기", Title = x.Name, Detail = x.KindLabel, Undo = UndoKind.StartupOn, UndoData = x.Key });
            W.Render();
        }

        private void ApplyRecommended(List<StartupItem> todo)
        {
            if (todo.Count == 0) return;
            if (!Ask.Confirm("sparkles", "끄기 권장 " + todo.Count + "개를 끌까요?", "등록은 그대로 두고 꺼 둠 — 언제든 다시 켤 수 있음",
                todo.Select(x => x.Name + " — " + (string.IsNullOrEmpty(x.Role) ? x.KindLabel : x.Role)).ToList(), "끄기")) return;
            var errs = new List<string>();
            foreach (var x in todo)
            {
                var err = StartupScanner.SetEnabled(x, false);
                if (err == null) History.Add(new HistoryEntry { Kind = "켜질 때 끄기", Title = x.Name, Detail = x.KindLabel, Undo = UndoKind.StartupOn, UndoData = x.Key });
                else errs.Add(x.Name + ": " + err);
            }
            S.LastNote = "켜질 때 뜨는 것 " + (todo.Count - errs.Count) + "개를 껐어요 — 다음 부팅부터 빨라짐";
            if (errs.Count > 0) Ask.Info("일부는 끄지 못했어요", string.Join("\n", errs), "warn");
            S.Notify();
        }

        private void DeleteLeftover(StartupItem x)
        {
            if (!CanChange(x)) return;
            if (!Ask.Confirm("trash", "잔재 등록을 지울까요?", "실행 파일이 없는 등록이라 지워도 영향 없음" + (x.Kind == StartupKind.Folder ? " — 바로 가기는 휴지통으로 감" : ""),
                new List<string> { x.Name + " — " + x.Location, x.Command }, "삭제")) return;
            var err = StartupScanner.Delete(x);
            if (err != null) { Ask.Info("지우지 못했어요", err, "warn"); return; }
            History.Add(new HistoryEntry { Kind = "잔재 삭제", Title = x.Name, Detail = x.KindLabel + " 잔재", ToRecycle = x.Kind == StartupKind.Folder });
            S.Startups.Remove(x);
            S.Notify();
        }
    }
}
