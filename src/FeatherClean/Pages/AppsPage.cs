using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>프로그램 — 지워도 되는 순서(1~5순위·유지), 역할과 지우면 생기는 일, 여러 개 한꺼번에 제거</summary>
    public sealed class AppsPage : PageBase
    {
        public static string Filter = "all";
        private string _search = "";
        private string _sort = "priority";
        private readonly HashSet<string> _picked = new HashSet<string>();
        private StackPanel _list;
        private TextBlock _sumText;
        private Button _goBtn;

        public AppsPage(MainWindow w) : base(w) { }
        public override string Id { get { return "apps"; } }
        public override string Emoji { get { return "package"; } }
        public override string Label { get { return "설치된 프로그램"; } }
        public override string Badge { get { return S.Apps == null || S.AppsRemovable == 0 ? null : S.AppsRemovable.ToString(); } }

        private static readonly string[][] Filters =
        {
            new[] { "all", "전체" }, new[] { "remove", "지워도 됨", "바로 지워도 됨·지우기 권장" }, new[] { "security", "은행·공공 보안", "은행·공공 사이트에 접속할 때 설치된 보안 프로그램" }, new[] { "unused", "안 쓰면 지우기" },
            new[] { "dev", "개발 도구" }, new[] { "check", "확인 필요", "판단 규칙에 없거나 확인이 필요한 것" }, new[] { "keep", "남겨 두기" }, new[] { "orphan", "목록에만 남은 것", "이미 지워졌는데 설치 목록에만 남은 항목" },
        };

        private bool Match(InstalledApp a, string f)
        {
            switch (f)
            {
                case "remove": return a.Priority == 1 || a.Priority == 2;
                case "security": return a.IsSecurityModule;
                case "unused": return a.Priority == 3;
                case "dev": return a.Priority == 4;
                case "check": return a.Priority == 5 || a.Priority == 0;
                case "keep": return a.Priority == 9;
                case "orphan": return a.IsOrphan;
                default: return true;
            }
        }

        public override void Refresh() { S.RescanApps(); }

        public override FrameworkElement Build()
        {
            var keys = new[] { "priority", "size", "date", "name" };
            var sort = U.Segments(new[] { "추천순", "크기순", "최근 설치", "이름순" }, Array.IndexOf(keys, _sort), i => { _sort = keys[i]; W.Render(); });
            var tools = HeadTools(SearchBox(_search, "이름·회사 검색", t => { _search = t; FillList(); }, 220),
                U.GlyphBtn(Emo.GRefresh, () => S.RescanApps(), "다시 검사 (F5)"));
            var head = U.PageHead("package", "설치된 프로그램", "지워도 되는 순서대로 보여 드려요. 모르는 프로그램은 설명과 웹 검색으로 확인하고, 여러 개를 골라 한 번에 지울 수 있어요.", tools);
            if (S.Apps == null || S.ScanningApps)
                return Frame(head, U.Empty("m-search", "설치된 프로그램을 읽는 중이에요", "제어판 목록과 스토어 앱을 함께 확인해요."));

            var body = new StackPanel();
            if (S.SecurityModules > 0 && !Settings.Bool("hideSandboxCard", false)) body.Children.Add(SandboxCard());
            body.Children.Add(FilterRow(FilterChips(Filters, Filter, k => S.Apps.Count(a => Match(a, k)), k => { Filter = k; W.Render(); }), sort));

            _list = new StackPanel();
            body.Children.Add(U.Card(_list, 6));
            FillList();

            _sumText = U.T("", 15, FontWeights.Bold);
            var left = U.V(_sumText, U.Sub("줄을 누르면 골라져요. 지울 때 사용자 계정 컨트롤 창이 뜨면 '예'를 눌러 주세요.", 12));
            var quick = U.Switch("조용히 삭제", Settings.QuietUninstall, v => Settings.QuietUninstall = v);
            quick.ToolTip = "MSI·Inno로 설치한 프로그램은 제거 창 없이 지워요. 나머지는 원래 제거 창이 떠요.";
            quick.VerticalAlignment = VerticalAlignment.Center;
            var pickBtn = U.Btn("지워도 되는 것 모두 고르기", () =>
            {
                foreach (var a in S.Apps.Where(x => x.Priority == 1 || x.Priority == 2)) _picked.Add(a.Id);
                W.Render();
            }, "Pill");
            var clear = U.Btn("고르기 취소", () => { _picked.Clear(); W.Render(); }, "Ghost");
            _goBtn = U.Btn("고른 프로그램 지우기", Uninstall, "Danger", "trash");
            UpdateSum();
            return Frame(head, body, Footer(left, quick, pickBtn, clear, _goBtn));
        }

        private FrameworkElement SandboxCard()
        {
            int sec = S.SecurityModules;
            var g = Columns(Auto, Star(), Auto, Auto);
            var im = Emo.Img("bank", 34);
            im.Margin = new Thickness(0, 0, 14, 0);
            g.Children.Add(im);
            var title = sec > 0 ? "은행·공공 사이트용 보안 프로그램이 " + sec + "개 설치돼 있어요" : "은행·공공 보안 프로그램, PC에 설치하지 않고 쓰기";
            var desc = sec > 0 ? "백그라운드에 상주하면서 PC 속도에 영향을 줘요. 지워도 사이트에 접속하면 필요할 때 다시 설치하라고 알려 줘요. 다음부터는 샌드박스(한 번 쓰고 사라지는 가상 PC)에서 열면 PC에 남지 않아요."
                               : "샌드박스(한 번 쓰고 사라지는 가상 PC)에서 홈택스나 은행을 열면, 창을 닫을 때 보안 프로그램도 함께 사라져요.";
            g.Children.Add(At(U.V(U.T(title, 14.5, FontWeights.Bold), U.M(U.Sub(desc, 12.5, true), 0, 3, 0, 0)), 1));
            if (sec > 0)
            {
                var only = U.Btn("한 번에 지우기", () => W.Navigate("security"), "Pill", null, "보안 프로그램과 남은 인증서·폴더를 한 번에 정리해요");
                only.Margin = new Thickness(12, 0, 0, 0);
                g.Children.Add(At(only, 2));
            }
            var sb = U.Btn("샌드박스에서 열기", () => SandboxDialog.Open(W), "Soft");
            sb.Margin = new Thickness(8, 0, 0, 0);
            g.Children.Add(At(sb, 3));
            var hide = U.GlyphBtn(Emo.GClose, () => { Settings.Set("hideSandboxCard", true); W.Render(); }, "이 안내 숨기기", 28);
            hide.Margin = new Thickness(6, 0, -6, 0);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(At(hide, 4));
            var card = U.Card(g, 16);
            card.Background = Theme.B(Theme.MintSoft);
            card.BorderBrush = Theme.B(Theme.MintSoft);
            card.Margin = new Thickness(0, 0, 0, 12);
            return card;
        }

        private IEnumerable<InstalledApp> Visible()
        {
            var q = S.Apps.Where(a => Match(a, Filter));
            if (!string.IsNullOrWhiteSpace(_search))
            {
                var s = _search.Trim();
                q = q.Where(a => a.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || a.Publisher.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0 || a.Role.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            switch (_sort)
            {
                case "size": return q.OrderByDescending(a => a.Size);
                case "date": return q.OrderByDescending(a => a.InstallDate);
                case "name": return q.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase);
                default: return q.OrderBy(a => a.Priority == 0 ? 6 : a.Priority).ThenByDescending(a => a.Size).ThenBy(a => a.Name);
            }
        }

        private void FillList()
        {
            if (_list == null) return;
            _list.Children.Clear();
            var items = Visible().ToList();
            if (items.Count == 0) { _list.Children.Add(U.Empty("m-sleepy", "맞는 프로그램이 없어요", "거르기나 검색어를 바꿔 보세요.")); return; }
            int lastP = -1;
            foreach (var a in items)
            {
                if (_sort == "priority" && a.Priority != lastP)
                {
                    lastP = a.Priority;
                    var h = U.T(Kb.AppPriorityLabel(a.Priority) + " · " + items.Count(x => x.Priority == a.Priority) + "개", 12.5, FontWeights.Bold, Theme.B(Theme.Sub));
                    h.Margin = new Thickness(14, _list.Children.Count == 0 ? 8 : 16, 0, 2);
                    _list.Children.Add(h);
                }
                _list.Children.Add(Row(a));
            }
        }

        private FrameworkElement Row(InstalledApp a)
        {
            var g = Columns(Px(34), Px(44), Star(), Px(86), Px(132));
            var c = U.Check(_picked.Contains(a.Id), v => { if (v) _picked.Add(a.Id); else _picked.Remove(a.Id); UpdateSum(); });
            g.Children.Add(c);
            g.Children.Add(At(AppIcons.For(a.IsStoreApp ? null : (a.DisplayIcon.Length > 0 ? a.DisplayIcon : null), 30, a.IsStoreApp ? "package" : "cd"), 1));
            var title = U.H(U.T(a.Name, 14, FontWeights.SemiBold), U.M(U.PriorityChip(a.Priority), 8, 0, 0, 0),
                a.IsSecurityModule ? U.SecurityChip() : null, a.IsStoreApp ? U.Chip("스토어 앱", Theme.Sub, Theme.Hover) : null);
            var meta = string.Join(" · ", new[] { a.Publisher, string.IsNullOrEmpty(a.Version) ? null : "v" + a.Version, a.InstallDate == DateTime.MinValue ? null : Fmt.Date(a.InstallDate) + " 설치" }.Where(x => !string.IsNullOrEmpty(x)));
            var info = U.V(title, U.M(U.Sub(meta, 12), 0, 3, 0, 0));
            if (!string.IsNullOrEmpty(a.Role)) info.Children.Add(U.Explain(a.Role, a.Impact));
            else info.Children.Add(U.Explain(null, "판단 규칙에 없는 프로그램이에요. 무엇인지 모르겠으면 '웹 검색'으로 먼저 확인해 보세요."));
            g.Children.Add(At(info, 2));
            var size = U.T(a.Size > 0 ? Fmt.Size(a.Size) : "", 13, FontWeights.SemiBold, Theme.B(Theme.Sub));
            size.HorizontalAlignment = HorizontalAlignment.Right;
            size.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(At(size, 3));
            var acts = U.H(U.GlyphBtn(Emo.GGlobe, () => Shell.WebSearch(a.Name + " " + a.Publisher + " 무엇"), "웹 검색", 30),
                string.IsNullOrEmpty(a.InstallLocation) ? null : U.GlyphBtn(Emo.GFolder, () => Shell.ShowInExplorer(a.InstallLocation), "설치 폴더 열기", 30));
            var del = U.Btn("지우기", () => { Uninstall(new List<InstalledApp> { a }); }, "Pill");
            del.FontSize = 12;
            del.Padding = new Thickness(12, 5, 12, 5);
            del.Margin = new Thickness(4, 0, 0, 0);
            acts.Children.Add(del);
            acts.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(At(acts, 4));
            return U.Row(g, null, 12, () => { c.IsChecked = c.IsChecked != true; });
        }

        private void UpdateSum()
        {
            if (_sumText == null || S.Apps == null) return;
            var sel = S.Apps.Where(a => _picked.Contains(a.Id)).ToList();
            _sumText.Text = sel.Count == 0 ? "지울 프로그램을 골라 주세요" : sel.Count + "개 골랐어요" + (sel.Sum(a => a.Size) > 0 ? " · " + Fmt.Size(sel.Sum(a => a.Size)) : "");
            if (_goBtn != null) _goBtn.IsEnabled = sel.Count > 0;
        }

        private void Uninstall()
        {
            Uninstall(S.Apps.Where(a => _picked.Contains(a.Id)).ToList());
        }

        public void Uninstall(List<InstalledApp> sel)
        {
            if (sel.Count == 0) return;
            if (UninstallDialog.ConfirmAndRun(W, sel)) foreach (var a in sel) _picked.Remove(a.Id);
        }
    }
}
