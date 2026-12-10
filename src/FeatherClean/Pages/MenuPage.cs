using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>오른쪽 클릭 메뉴 — 프로그램들이 탐색기 메뉴에 붙인 항목을 끄고 켬 (이 사용자 설정만 바꿈, 되돌릴 수 있음)</summary>
    public sealed class MenuPage : PageBase
    {
        private bool _showWindows;
        private string _search = "";
        private StackPanel _list;
        private bool _changed;

        public MenuPage(MainWindow w) : base(w) { }
        public override string Id { get { return "menu"; } }
        public override string Emoji { get { return "point"; } }
        public override string Label { get { return "오른쪽 클릭 메뉴"; } }
        public override string Tip { get { return "탐색기에서 오른쪽 클릭하면 나오는 메뉴를 정리해요"; } }

        public override void Refresh() { S.RescanMenus(); }

        public override FrameworkElement Build()
        {
            var restart = U.Btn("탐색기 다시 시작", RestartExplorer, "Pill", "repeat", "바뀐 메뉴가 바로 안 보이면 눌러 주세요. 열린 탐색기 창이 닫혔다 다시 열려요.");
            var tools = HeadTools(SearchBox(_search, "이름 검색", t => { _search = t; FillList(); }, 180), restart,
                U.GlyphBtn(Emo.GRefresh, () => S.RescanMenus(), "다시 검사 (F5)"));
            var head = U.PageHead("point", "오른쪽 클릭 메뉴",
                "프로그램들이 탐색기의 오른쪽 클릭 메뉴에 붙여 둔 항목이에요. 쓰지 않는 것을 끄면 메뉴가 짧아지고 빨리 열려요. 끈 항목은 언제든 다시 켤 수 있어요.", tools);
            if (S.Menus == null || S.ScanningMenus)
                return Frame(head, U.Empty("m-search", "메뉴 항목을 읽는 중이에요", "파일·폴더·바탕 화면 메뉴를 함께 확인해요."));

            var body = new StackPanel();
            int win = S.Menus.Count(e => e.IsWindows);
            var sw = U.Switch("Windows 기본 항목도 보기 (" + win + "개)", _showWindows, v => { _showWindows = v; W.Render(); });
            sw.ToolTip = "Copilot에 물어보기·공유·OneDrive 같은 Windows 기본 항목이에요. 끄면 윈도우 기능 일부가 메뉴에서 사라져요.";
            body.Children.Add(FilterRow(new WrapPanel(), sw));
            if (_changed)
                body.Children.Add(U.M(U.Banner("info", "새로 연 탐색기 창부터 바뀐 메뉴가 보여요. 바로 안 바뀌면 '탐색기 다시 시작'을 눌러 주세요.", Theme.AccentDeep, Theme.AccentSoft), 0, 0, 0, 10));
            _list = new StackPanel();
            body.Children.Add(U.Card(_list, 6));
            FillList();

            int on = S.Menus.Count(e => e.Enabled && (_showWindows || !e.IsWindows)), off = S.Menus.Count(e => !e.Enabled && (_showWindows || !e.IsWindows));
            var left = U.V(U.T("켜진 항목 " + on + "개 · 끈 항목 " + off + "개", 15, FontWeights.Bold),
                U.Sub("Windows 11에서는 '더 많은 옵션 표시' 안의 메뉴도 함께 바뀌어요. 끄고 켠 기록은 '기록·설정'에 남아요.", 12));
            return Frame(head, body, Footer(left));
        }

        private void FillList()
        {
            if (_list == null || S.Menus == null) return;
            _list.Children.Clear();
            var q = S.Menus.Where(e => _showWindows || !e.IsWindows);
            if (!string.IsNullOrWhiteSpace(_search))
            {
                var s = _search.Trim();
                q = q.Where(e => e.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || e.Publisher.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            var items = q.ToList();
            if (items.Count == 0)
            {
                _list.Children.Add(U.Empty("m-sleepy", string.IsNullOrWhiteSpace(_search) ? "프로그램이 붙인 메뉴 항목이 없어요" : "맞는 항목이 없어요",
                    string.IsNullOrWhiteSpace(_search) ? "오른쪽 클릭 메뉴가 깔끔해요." : "검색어를 바꿔 보세요."));
                return;
            }
            bool lastWin = false;
            foreach (var e in items)
            {
                if (e.IsWindows && !lastWin && _list.Children.Count > 0)
                {
                    var h = U.T("Windows 기본 항목", 12.5, FontWeights.Bold, Theme.B(Theme.Sub));
                    h.Margin = new Thickness(14, 16, 0, 2);
                    _list.Children.Add(h);
                }
                lastWin = e.IsWindows;
                _list.Children.Add(Row(e));
            }
        }

        private FrameworkElement Row(MenuEntry e)
        {
            var g = Columns(Px(44), Star(), Auto);
            var ic = AppIcons.For(e.File != null && e.File.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? e.File : null, 28, e.Packaged ? "package" : "point");
            g.Children.Add(ic);
            var title = U.H(U.T(e.Name, 14, FontWeights.SemiBold), U.M(U.Chip(e.KindLabel, Theme.Sub, Theme.Hover, null, 11), 8, 0, 0, 0),
                e.Extended ? U.M(U.Chip("Shift 누를 때", Theme.Sub, Theme.Hover, null, 11), 6, 0, 0, 0) : null,
                e.MachineOff ? U.M(U.Chip("관리자가 꺼 둠", Theme.Warn, Theme.WarnSoft, "key", 11), 6, 0, 0, 0) : null);
            var where = "보이는 곳: " + string.Join("·", e.Where.Distinct());
            var meta = string.Join(" · ", new[] { e.Publisher, where }.Where(x => !string.IsNullOrEmpty(x)));
            var info = U.V(title, U.M(U.Sub(meta, 12), 0, 3, 0, 0));
            if (!string.IsNullOrEmpty(e.File) && !e.Packaged)
            {
                var f = U.Sub(e.File, 11.5);
                f.TextTrimming = TextTrimming.CharacterEllipsis;
                f.ToolTip = e.File;
                info.Children.Add(U.M(f, 0, 2, 0, 0));
            }
            if (e.IsWindows) info.Children.Add(U.Explain(null, "⚠ Windows 기본 항목이에요. 끄면 이 기능을 메뉴에서 쓸 수 없어요."));
            g.Children.Add(At(info, 1));
            var sw = U.Switch(e.Enabled ? "켜짐" : "꺼짐", e.Enabled, v => Toggle(e, v));
            sw.VerticalAlignment = VerticalAlignment.Center;
            sw.Margin = new Thickness(12, 0, 4, 0);
            if (e.MachineOff && !Env.IsAdmin) sw.ToolTip = "관리자 권한으로 열어야 켤 수 있어요";
            g.Children.Add(At(sw, 2));
            return U.Row(g, null, 12);
        }

        private void Toggle(MenuEntry e, bool on)
        {
            if (e.Enabled == on) return;
            if (on && e.MachineOff && !Env.IsAdmin) { W.NeedAdmin("관리자가 꺼 둔 메뉴 항목 켜기"); W.Render(); return; }
            var err = S.Demo ? null : ContextMenus.SetEnabled(e, on);
            if (S.Demo) e.Enabled = on;
            if (err != null) { Ask.Info("바꾸지 못했어요", err, "warn"); W.Render(); return; }
            History.Add(on
                ? new HistoryEntry { Kind = "메뉴 항목 켜기", Title = e.Name, Detail = "오른쪽 클릭 메뉴 · " + e.KindLabel }
                : new HistoryEntry { Kind = "메뉴 항목 끄기", Title = e.Name, Detail = "오른쪽 클릭 메뉴 · " + e.KindLabel, Undo = UndoKind.MenuOn, UndoData = e.Key });
            _changed = true;
            W.Render();
        }

        private void RestartExplorer()
        {
            if (!Ask.Confirm("repeat", "탐색기를 다시 시작할까요?", "작업 표시줄과 열린 탐색기 창이 잠깐 사라졌다가 다시 나타나요. 복사·이동 중인 파일이 있으면 끝난 뒤에 눌러 주세요.", null, "다시 시작")) return;
            if (!S.Demo) Work.Run(W, "탐색기를 다시 시작하는 중", () => { ContextMenus.RestartExplorer(); return null; }, null);
            _changed = false;
            W.Render();
        }
    }
}
