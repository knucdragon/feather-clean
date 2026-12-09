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
        public override string Label { get { return "시작프로그램"; } }
        public override string Tip { get { return "부팅할 때 자동으로 실행되는 프로그램"; } }
        public override string Badge { get { return S.Startups == null || S.StartupRecommended == 0 ? null : S.StartupRecommended.ToString(); } }

        private static bool IsApp(StartupItem s) { return s.Kind == StartupKind.Run || s.Kind == StartupKind.Folder || s.Kind == StartupKind.StoreApp; }

        private static bool Match(StartupItem s, string f)
        {
            switch (f)
            {
                case "apps": return IsApp(s);
                case "recommend": return s.Enabled && s.Priority == 2;
                case "leftover": return s.Priority == 1;
                case "task": return s.Kind == StartupKind.Task;
                case "service": return s.Kind == StartupKind.Service;
                case "off": return !s.Enabled;
                // '전체'에서는 서비스가 너무 많으니 판단 규칙에 걸린 것만 보여 줌 (나머지는 '서비스'에서)
                default: return s.Kind != StartupKind.Service || s.Priority != 0;
            }
        }

        private static readonly string[][] Filters =
        {
            new[] { "all", "전체" }, new[] { "recommend", "꺼도 되는 것", "부팅할 때 자동으로 실행할 필요가 없는 것" }, new[] { "leftover", "남은 항목", "삭제된 프로그램이 목록에 남긴 항목" },
            new[] { "apps", "일반 시작프로그램" }, new[] { "task", "예약 작업" }, new[] { "service", "서비스" }, new[] { "off", "꺼 둔 것" },
        };

        public override void Refresh() { S.RescanStartup(); }

        public override FrameworkElement Build()
        {
            var tools = HeadTools(SearchBox(_search, "이름·회사 검색", t => { _search = t; FillList(); }, 220),
                U.GlyphBtn(Emo.GRefresh, () => S.RescanStartup(), "다시 검사 (F5)"));
            var head = U.PageHead("rocket", "시작프로그램", "윈도우를 시작할 때 자동으로 실행되는 프로그램이에요. 자동 실행을 꺼도 프로그램은 지워지지 않고, 언제든 다시 켤 수 있어요.", tools);
            if (S.Startups == null || S.ScanningStartup)
                return Frame(head, U.Empty("m-search", "시작프로그램을 찾는 중이에요", "일반 시작프로그램, 예약 작업, 서비스를 차례로 확인해요."));

            var body = new StackPanel();
            if (!Env.IsAdmin && S.Startups.Any(x => x.NeedsAdmin && x.Enabled && (x.Priority == 1 || x.Priority == 2)))
                body.Children.Add(U.Banner("key", "모든 사용자용 항목과 서비스는 관리자 권한이 있어야 바꿀 수 있어요.", Theme.Sub, Theme.Hover,
                    U.Btn("관리자 권한으로 열기", () => W.NeedAdmin("모든 사용자용 시작 항목 바꾸기"), "Soft")));
            var group = U.Switch("프로그램별로 묶기", Settings.GroupStartup, v => { Settings.GroupStartup = v; W.Render(); });
            body.Children.Add(FilterRow(FilterChips(Filters, _filter, k => S.Startups.Count(x => Match(x, k)), k => { _filter = k; W.Render(); }), group));

            _list = new StackPanel();
            body.Children.Add(_list);
            FillList();

            var todo = S.Startups.Where(x => x.Enabled && x.Priority == 2 && (Env.IsAdmin || !x.NeedsAdmin)).ToList();
            var left = U.V(U.T(todo.Count > 0 ? "꺼도 되는 것 " + todo.Count + "개가 켜져 있어요" : "꺼도 되는 것은 모두 꺼져 있어요", 15, FontWeights.Bold),
                U.Sub("예약 작업과 서비스는 잘 아는 것만 바꾸는 편이 좋아요.", 12));
            var go = U.Btn("꺼도 되는 것 모두 끄기", () => ApplyRecommended(todo), "Primary", "sparkles");
            go.IsEnabled = todo.Count > 0;
            return Frame(head, body, Footer(left, go));
        }

        private IEnumerable<StartupItem> Visible()
        {
            var q = S.Startups.Where(x => Match(x, _filter));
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
            if (items.Count == 0) { _list.Children.Add(U.Card(U.Empty("m-sleepy", "맞는 항목이 없어요", "거르기나 검색어를 바꿔 보세요."), 6)); return; }
            if (Settings.GroupStartup)
            {
                var groups = items.GroupBy(x => string.IsNullOrEmpty(x.Owner) ? x.Name : x.Owner, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g.Min(x => Rank(x.Priority))).ThenByDescending(g => g.Count(x => x.Enabled)).ThenBy(g => g.Key);
                foreach (var g in groups)
                {
                    var list = g.OrderBy(x => Rank(x.Priority)).ThenBy(x => x.Kind).ToList();
                    var h = U.H(U.T(g.Key, 13.5, FontWeights.Bold), U.M(U.Sub(list.Count + "개 중 " + list.Count(x => x.Enabled) + "개 켜짐", 12), 8, 0, 0, 0));
                    h.Margin = new Thickness(4, 16, 0, 6);
                    _list.Children.Add(h);
                    var card = new StackPanel();
                    foreach (var x in list) card.Children.Add(Row(x));
                    _list.Children.Add(U.Card(card, 6));
                }
            }
            else
            {
                // 순위별로 나눠 보여 줌 (잔재 → 꺼도 되는 것 → 쓰는지에 따라 → 판단 보류 → 유지)
                var card = new StackPanel();
                int last = -1;
                foreach (var x in items.OrderBy(x => Rank(x.Priority)).ThenBy(x => x.Kind).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    if (x.Priority != last)
                    {
                        last = x.Priority;
                        var h = U.T(Kb.StartupPriorityLabel(x.Priority) + " · " + items.Count(y => y.Priority == x.Priority) + "개", 12.5, FontWeights.Bold, Theme.B(Theme.Sub));
                        h.Margin = new Thickness(14, card.Children.Count == 0 ? 8 : 16, 0, 2);
                        h.ToolTip = Kb.StartupPriorityHelp(x.Priority);
                        card.Children.Add(h);
                    }
                    card.Children.Add(Row(x));
                }
                _list.Children.Add(U.Card(card, 6));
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
            if (!string.IsNullOrEmpty(x.Role) || !string.IsNullOrEmpty(x.Impact)) info.Children.Add(U.Explain(x.Role, x.Impact));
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
                var del = U.Btn("지우기", () => DeleteLeftover(x), "Pill");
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
                if (!Ask.Confirm("warn", "'" + x.Name + "' 끌까요?", string.IsNullOrEmpty(x.Impact) ? "켜 두기를 권하는 항목이에요." : x.Impact.TrimStart('⚠', ' '), null, "그래도 끄기", true)) { W.Render(); return; }
            }
            var err = StartupScanner.SetEnabled(x, on);
            if (err != null) { Ask.Info("바꾸지 못했어요", x.Name + ": " + err, "warn"); W.Render(); return; }
            History.Add(on
                ? new HistoryEntry { Kind = "시작프로그램 켜기", Title = x.Name, Detail = x.KindLabel }
                : new HistoryEntry { Kind = "시작프로그램 끄기", Title = x.Name, Detail = x.KindLabel, Undo = UndoKind.StartupOn, UndoData = x.Key });
            W.Render();
        }

        private void ApplyRecommended(List<StartupItem> todo)
        {
            if (todo.Count == 0) return;
            if (!Ask.Confirm("sparkles", "꺼도 되는 시작프로그램 " + todo.Count + "개를 끌까요?", "항목은 그대로 두고 자동 실행만 꺼요. 언제든 다시 켤 수 있어요.",
                todo.Select(x => x.Name + " — " + x.KindLabel).ToList(), "끄기")) return;
            var errs = new List<string>();
            foreach (var x in todo)
            {
                var err = StartupScanner.SetEnabled(x, false);
                if (err == null) History.Add(new HistoryEntry { Kind = "시작프로그램 끄기", Title = x.Name, Detail = x.KindLabel, Undo = UndoKind.StartupOn, UndoData = x.Key });
                else errs.Add(x.Name + ": " + err);
            }
            S.LastNote = "시작프로그램 " + (todo.Count - errs.Count) + "개를 껐어요. 다음에 PC를 켤 때부터 빨라져요.";
            if (errs.Count > 0) Ask.Info("일부는 끄지 못했어요", string.Join("\n", errs), "warn");
            S.Notify();
        }

        private void DeleteLeftover(StartupItem x)
        {
            if (!CanChange(x)) return;
            if (!Ask.Confirm("trash", "남은 항목을 지울까요?", "실행 파일이 없는 항목이라 지워도 PC에 영향을 주지 않아요." + (x.Kind == StartupKind.Folder ? " 바로 가기는 휴지통으로 옮겨요." : ""),
                new List<string> { x.Name + " — " + x.Location, x.Command }, "지우기")) return;
            var err = StartupScanner.Delete(x);
            if (err != null) { Ask.Info("지우지 못했어요", err, "warn"); return; }
            History.Add(new HistoryEntry { Kind = "남은 항목 정리", Title = x.Name, Detail = x.KindLabel + " 남은 항목", ToRecycle = x.Kind == StartupKind.Folder });
            S.Startups.Remove(x);
            S.Notify();
        }
    }
}
