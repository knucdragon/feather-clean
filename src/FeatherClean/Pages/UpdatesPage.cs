using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>프로그램 업데이트 — winget(앱 설치 관리자)으로 새 버전이 나온 프로그램을 모아 골라서 업데이트</summary>
    public sealed class UpdatesPage : PageBase
    {
        private readonly HashSet<string> _off = new HashSet<string>();
        private TextBlock _sumText;
        private Button _goBtn;
        private bool _asked;

        public UpdatesPage(MainWindow w) : base(w) { }
        public override string Id { get { return "updates"; } }
        public override string Emoji { get { return "repeat"; } }
        public override string Label { get { return "프로그램 업데이트"; } }
        public override string Badge { get { return S.Updates == null || S.Updates.Items.Count == 0 ? null : S.Updates.Items.Count.ToString(); } }
        public override string Tip { get { return "새 버전이 나온 프로그램을 모아 한 번에 업데이트해요"; } }

        public override void Refresh() { S.CheckUpdates(); }

        public override FrameworkElement Build()
        {
            // 처음 열 때 한 번만 자동으로 확인 (인터넷을 쓰므로 프로그램을 켤 때는 하지 않음)
            if (!_asked && S.Updates == null && !S.ScanningUpdates && !S.Demo) { _asked = true; S.CheckUpdates(); }
            var tools = HeadTools(U.GlyphBtn(Emo.GRefresh, () => S.CheckUpdates(), "다시 확인 (F5)"));
            var head = U.PageHead("repeat", "프로그램 업데이트",
                "새 버전이 나온 프로그램을 모아 보여 드려요. 골라서 한 번에 업데이트해요. 업데이트에는 Windows 기본 도구인 winget(앱 설치 관리자)을 써요.", tools);
            if (S.ScanningUpdates || (S.Updates == null && !S.Demo))
                return Frame(head, U.Empty("m-search", "새 버전을 확인하는 중이에요", "인터넷으로 확인해서 30초쯤 걸릴 수 있어요."));
            var r = S.Updates ?? new UpdateReport();
            if (r.NoWinget)
                return Frame(head, U.Card(U.Empty("m-sleepy", "이 PC에는 winget이 없어요",
                    "Microsoft Store에서 '앱 설치 관리자'를 설치하면 쓸 수 있어요. 회사 PC는 관리자가 막아 두었을 수도 있어요.",
                    U.Btn("Microsoft Store에서 열기", () => Shell.Open("ms-windows-store://pdp/?productid=9NBLGGH4NNS1"), "Soft", "package")), 10));
            if (r.Error != null && r.Items.Count == 0)
                return Frame(head, U.Card(U.Empty("m-sleepy", "업데이트를 확인하지 못했어요", r.Error, U.Btn("다시 확인", () => S.CheckUpdates(), "Soft")), 10));
            if (r.Items.Count == 0)
                return Frame(head, U.Card(U.Empty("m-cheer", "모두 최신 버전이에요", Fmt.Date(r.Checked) + " " + r.Checked.ToString("HH:mm") + "에 확인했어요. winget으로 관리하는 프로그램만 확인해요."), 10));

            var body = new StackPanel();
            body.Children.Add(GroupHead("새 버전이 나온 프로그램", r.Items.Count + "개 · " + r.Checked.ToString("HH:mm") + " 확인"));
            var list = new StackPanel();
            foreach (var u in r.Items) list.Children.Add(Row(u));
            body.Children.Add(U.Card(list, 6));

            _sumText = U.T("", 15, FontWeights.Bold);
            var left = U.V(_sumText, U.Sub("업데이트하는 동안 그 프로그램은 닫아 두세요. 설치 승인 창이 뜨면 '예'를 눌러 주세요.", 12));
            var all = U.Btn("모두 고르기", () => { _off.Clear(); W.Render(); }, "Pill");
            _goBtn = U.Btn("고른 프로그램 업데이트", Run, "Primary", "repeat");
            UpdateSum();
            return Frame(head, body, Footer(left, all, _goBtn));
        }

        private FrameworkElement Row(AppUpdate u)
        {
            var g = Columns(Px(34), Px(44), Star(), Auto);
            var c = U.Check(u.CanUpgrade && !_off.Contains(u.Id), v => { if (v) _off.Remove(u.Id); else _off.Add(u.Id); UpdateSum(); });
            c.IsEnabled = u.CanUpgrade;
            g.Children.Add(c);
            var icon = u.App != null && !u.App.IsStoreApp && u.App.DisplayIcon.Length > 0 ? u.App.DisplayIcon : null;
            g.Children.Add(At(AppIcons.For(icon, 30, u.Source == "msstore" ? "package" : "cd"), 1));
            var title = U.H(U.T(u.Name, 14, FontWeights.SemiBold), u.Source.Length > 0 ? U.M(U.Chip(u.Source == "msstore" ? "Microsoft Store" : "winget", Theme.Sub, Theme.Hover, null, 11), 8, 0, 0, 0) : null);
            var ver = U.H(U.T(u.Current, 12.5, null, Theme.B(Theme.Sub)), U.M(U.T("→", 12.5, null, Theme.B(Theme.Sub)), 6, 0, 6, 0), U.T(u.Available, 12.5, FontWeights.Bold, Theme.B(Theme.AccentDeep)));
            var info = U.V(title, U.M(ver, 0, 3, 0, 0), U.M(U.Sub(u.Id, 11.5), 0, 2, 0, 0));
            if (!u.CanUpgrade) info.Children.Add(U.Explain(null, "⚠ 이름이 길어 자동으로 업데이트할 수 없어요. 그 프로그램에서 직접 업데이트해 주세요."));
            g.Children.Add(At(info, 2));
            var acts = U.H(U.GlyphBtn(Emo.GGlobe, () => Shell.WebSearch(u.Name + " " + u.Available + " 업데이트 내용"), "바뀐 점 웹 검색", 30));
            acts.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(At(acts, 3));
            return U.Row(g, null, 12, () => { if (u.CanUpgrade) c.IsChecked = c.IsChecked != true; });
        }

        private List<AppUpdate> Picked()
        {
            return S.Updates == null ? new List<AppUpdate>() : S.Updates.Items.Where(u => u.CanUpgrade && !_off.Contains(u.Id)).ToList();
        }

        private void UpdateSum()
        {
            if (_sumText == null) return;
            int n = Picked().Count;
            _sumText.Text = n == 0 ? "업데이트할 프로그램을 골라 주세요" : n + "개를 업데이트해요";
            if (_goBtn != null) _goBtn.IsEnabled = n > 0;
        }

        private void Run()
        {
            var sel = Picked();
            if (sel.Count == 0) return;
            if (!Ask.Confirm("repeat", sel.Count + "개 프로그램을 업데이트할까요?", null, sel.Select(u => u.Name + "  " + u.Current + " → " + u.Available).ToList(), "업데이트", false,
                "하나씩 차례로 조용히 설치해요. 프로그램에 따라 설치 승인 창이 뜰 수 있어요.")) return;
            new UpdateDialog(W, sel).ShowDialog();
            S.Updates = null;
            S.CheckUpdates();
            S.RescanApps();
        }
    }

    /// <summary>업데이트 진행 창 — 프로그램마다 상태를 보여 줌</summary>
    public sealed class UpdateDialog : Dialog
    {
        private readonly MainWindow _w;
        private readonly List<AppUpdate> _items;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Dictionary<AppUpdate, TextBlock> _status = new Dictionary<AppUpdate, TextBlock>();
        private bool _running;

        public UpdateDialog(MainWindow w, List<AppUpdate> items) : base("repeat", "업데이트하는 중", 560)
        {
            _w = w;
            _items = items;
            var intro = U.Sub("설치 승인 창이 뜨면 '예'를 눌러 주세요. 끝날 때까지 이 창을 켜 두면 돼요.", 12.5, true);
            intro.Margin = new Thickness(0, 0, 0, 10);
            Body.Children.Add(intro);
            var list = new StackPanel();
            foreach (var u in items)
            {
                var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
                var n = U.T(u.Name + "  " + u.Available, 13.5, FontWeights.SemiBold);
                n.TextTrimming = TextTrimming.CharacterEllipsis;
                g.Children.Add(n);
                var st = U.Sub("기다리는 중", 12.5);
                st.TextTrimming = TextTrimming.CharacterEllipsis;
                st.TextAlignment = TextAlignment.Right;
                Grid.SetColumn(st, 1);
                g.Children.Add(st);
                _status[u] = st;
                list.Children.Add(g);
            }
            Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            AddButton("나머지 건너뛰기", "Pill", x => _cts.Cancel());
            Loaded += (s, e) => Start();
            Closing += (s, e) => { if (_running) { _cts.Cancel(); e.Cancel = true; } };
        }

        private void Set(AppUpdate u, string text, Color? c = null)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                TextBlock t;
                if (!_status.TryGetValue(u, out t)) return;
                t.Text = text;
                t.ToolTip = text;
                t.Foreground = Theme.B(c ?? Theme.Sub);
                t.FontWeight = c == null ? FontWeights.Normal : FontWeights.Bold;
            }));
        }

        private void Start()
        {
            _running = true;
            int ok = 0;
            Task.Run(() =>
            {
                foreach (var u in _items)
                {
                    if (_cts.IsCancellationRequested) { Set(u, "건너뜀"); continue; }
                    Set(u, "업데이트하는 중", Theme.AccentDeep);
                    var item = u;
                    var err = _w.S.Demo ? null : Winget.Upgrade(u, _cts.Token, line => Set(item, line, Theme.AccentDeep));
                    if (err == null)
                    {
                        ok++;
                        Set(u, "업데이트 완료", Theme.Ok);
                        History.Add(new HistoryEntry { Kind = "프로그램 업데이트", Title = u.Name, Detail = u.Current + " → " + u.Available });
                    }
                    else Set(u, err, err == "건너뜀" ? Theme.Warn : Theme.Danger);
                }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _running = false;
                    SetTitle(ok == _items.Count ? "모두 업데이트했어요" : ok == 0 ? "업데이트하지 못했어요" : "업데이트를 마쳤어요");
                    Buttons.Children.Clear();
                    AddButton("닫기", "Primary", x => x.Close(true));
                }));
            });
        }
    }
}
