using System;
using System.Collections.Generic;
using System.IO;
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
    /// <summary>은행·공공 사이트를 윈도 샌드박스에서 열기</summary>
    public static class SandboxDialog
    {
        public static void Open(MainWindow w)
        {
            var d = Make(w);
            d.ShowDialog();
        }

        public static Dialog Make(MainWindow w)
        {
            var d = new Dialog("bank", "샌드박스에서 은행·공공 사이트 열기", 600);
            var state = w.S.Demo ? SandboxState.Ready : Sandbox.Check(w.S.Info);
            d.Body.Children.Add(U.T("샌드박스는 창을 닫으면 안에서 설치한 것이 모두 사라지는 1회용 가상 PC예요. 보안 프로그램은 샌드박스 안에만 설치되고 내 PC에는 남지 않아요.", 13.5, null, null, true));

            if (state != SandboxState.Ready)
            {
                var color = state == SandboxState.HomeEdition ? Theme.Warn : Theme.AccentDeep;
                var soft = state == SandboxState.HomeEdition ? Theme.WarnSoft : Theme.AccentSoft;
                UIElement act = null;
                if (state == SandboxState.FeatureOff) act = U.Btn("Windows 기능 켜기/끄기 열기", Sandbox.OpenFeatures, "Soft");
                var ban = U.Banner(state == SandboxState.HomeEdition ? "warn" : "info", Sandbox.StateText(state), color, soft, act);
                ban.Margin = new Thickness(0, 14, 0, 0);
                d.Body.Children.Add(ban);
                if (state == SandboxState.HomeEdition)
                {
                    var alt = U.Sub("대신 이렇게 하면 돼요. 필요할 때만 보안 프로그램을 설치하고, 다 쓰면 '설치된 프로그램' 화면의 '은행·공공 보안' 거르기로 한꺼번에 지우세요.", 12.5, true);
                    alt.Margin = new Thickness(2, 10, 0, 0);
                    d.Body.Children.Add(alt);
                    d.AddButton("보안 프로그램 보러 가기", "Soft", x => { x.Close(false); AppsPage.Filter = "security"; w.Navigate("apps"); });
                    d.AddButton("닫기", "Pill", x => x.Close(false));
                    return d;
                }
                if (state == SandboxState.FeatureOff)
                {
                    var how = U.Sub("켜는 방법: 'Windows 기능 켜기/끄기' 창에서 'Windows 샌드박스'를 체크하고 확인을 누른 뒤 PC를 다시 시작하세요. 바이오스에서 가상화(VT-x·SVM)가 켜져 있어야 해요.", 12.5, true);
                    how.Margin = new Thickness(2, 10, 0, 0);
                    d.Body.Children.Add(how);
                }
            }

            Action<string> go = url =>
            {
                if (Sandbox.Check(w.S.Info) != SandboxState.Ready) { Ask.Info("샌드박스를 쓸 수 없어요", Sandbox.StateText(Sandbox.Check(w.S.Info)), "warn"); return; }
                var err = Sandbox.Launch(url, Settings.SandboxCerts);
                if (err != null) { Ask.Info("샌드박스를 열지 못했어요", err, "warn"); return; }
                d.Close(true);
                w.S.LastNote = "샌드박스를 여는 중이에요. 1분쯤 걸려요. 다 쓰고 창을 닫으면 안에서 설치한 보안 프로그램도 함께 사라져요.";
                w.S.Notify();
            };

            foreach (var grp in Sandbox.Sites.GroupBy(s => s.Group))
            {
                var h = U.T(grp.Key, 12.5, FontWeights.Bold, Theme.B(Theme.Sub));
                h.Margin = new Thickness(2, 14, 0, 6);
                d.Body.Children.Add(h);
                var wrap = new WrapPanel();
                foreach (var s in grp)
                {
                    var url = s.Url;
                    var b = U.Btn(s.Name, () => go(url), "Pill", s.Emoji, url);
                    b.Margin = new Thickness(0, 0, 6, 6);
                    b.IsEnabled = state == SandboxState.Ready;
                    wrap.Children.Add(b);
                }
                d.Body.Children.Add(wrap);
            }

            var custom = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            custom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            custom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBox { Padding = new Thickness(12, 7, 12, 7), Text = "" };
            var ph = U.Sub("다른 사이트 주소 (예: www.yu.ac.kr)", 13);
            ph.Margin = new Thickness(14, 0, 0, 0);
            ph.IsHitTestVisible = false;
            tb.TextChanged += (s, e) => ph.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            tb.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter && tb.Text.Trim().Length > 0) go(tb.Text); };
            custom.Children.Add(tb);
            custom.Children.Add(ph);
            var open = U.Btn("열기", () => { if (tb.Text.Trim().Length > 0) go(tb.Text); }, "Soft");
            open.Margin = new Thickness(8, 0, 0, 0);
            open.IsEnabled = state == SandboxState.Ready;
            tb.IsEnabled = state == SandboxState.Ready;
            Grid.SetColumn(open, 1);
            custom.Children.Add(open);
            d.Body.Children.Add(custom);

            var certs = Sandbox.HasCerts || w.S.Demo;
            if (certs)
            {
                var c = U.Check(Settings.SandboxCerts, v => Settings.SandboxCerts = v, "내 공동인증서(NPKI)를 샌드박스로 가져가기 (읽기 전용이라 원본은 바뀌지 않아요)");
                c.Margin = new Thickness(0, 14, 0, 0);
                d.Body.Children.Add(c);
            }
            var tips = U.Sub("처음 열 때 1분쯤 걸려요. 안에서 받은 파일은 창을 닫으면 사라지니 필요한 것은 복사해 두세요(복사·붙여 넣기와 인쇄는 돼요)." +
                (certs ? "" : " PC에 공동인증서 폴더가 없어요. 안에서 간편인증을 쓰거나 인증서를 가져오세요.") +
                " 일부 보안 프로그램은 가상 PC를 막기도 해요. 그럴 때는 PC에 설치해 쓰고, 다 쓴 뒤 '설치된 프로그램' 화면에서 지우세요.", 12, true);
            tips.Margin = new Thickness(0, 12, 0, 0);
            d.Body.Children.Add(tips);
            d.AddButton("닫기", "Pill", x => x.Close(false));
            return d;
        }
    }

    /// <summary>프로그램 여러 개를 차례로 지우고, 끝나면 남은 폴더를 찾아 휴지통으로</summary>
    public sealed class UninstallDialog : Dialog
    {
        private readonly MainWindow _w;
        private readonly List<InstalledApp> _apps;
        private readonly bool _quiet;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Dictionary<InstalledApp, TextBlock> _status = new Dictionary<InstalledApp, TextBlock>();
        private readonly List<InstalledApp> _removed = new List<InstalledApp>();
        private bool _running;

        /// <summary>확인 창 → 제거 창</summary>
        public static bool ConfirmAndRun(MainWindow w, List<InstalledApp> sel)
        {
            if (sel == null || sel.Count == 0) return false;
            var keep = sel.Where(a => a.Priority == 9).ToList();
            var warn = sel.Where(a => a.Impact.StartsWith("⚠")).Select(a => a.Name + ": " + a.Impact.TrimStart('⚠', ' ')).ToList();
            var items = sel.Select(a => a.Name + (a.Size > 0 ? " — " + Fmt.Size(a.Size) : "") + (a.Priority == 9 ? "  (유지 권장!)" : "") + (a.IsOrphan ? "  (목록에만 남은 항목)" : "")).ToList();
            var note = "프로그램마다 제거 프로그램을 차례로 실행해요. 끝나면 남은 폴더를 찾아 보여 드려요.";
            if (warn.Count > 0) note = "⚠ " + string.Join(" / ", warn) + " · " + note;
            if (keep.Count > 0) note = "⚠ '유지' 프로그램 " + keep.Count + "개가 들어 있음 — 지우면 다른 프로그램이 동작하지 않을 수 있음. " + note;
            if (!Ask.Confirm("trash", sel.Count + "개 프로그램을 지울까요?", null, items, "지우기", true, note)) return false;
            new UninstallDialog(w, sel, Settings.QuietUninstall).ShowDialog();
            w.S.RescanApps();
            w.S.RescanStartup();
            return true;
        }

        public UninstallDialog(MainWindow w, List<InstalledApp> apps, bool quiet) : base("trash", "프로그램 지우는 중", 560)
        {
            _w = w;
            _apps = apps;
            _quiet = quiet;
            var intro = U.Sub("제거 창이나 사용자 계정 컨트롤 창이 뜨면 안내에 따라 눌러 주세요. 끝날 때까지 이 창을 켜 두면 돼요.", 12.5, true);
            intro.Margin = new Thickness(0, 0, 0, 10);
            Body.Children.Add(intro);
            var list = new StackPanel();
            foreach (var a in apps)
            {
                var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var ic = AppIcons.For(a.IsStoreApp || a.DisplayIcon.Length == 0 ? null : a.DisplayIcon, 24, a.IsStoreApp ? "package" : "cd");
                ic.Margin = new Thickness(0, 0, 10, 0);
                g.Children.Add(ic);
                var n = U.T(a.Name, 13.5, FontWeights.SemiBold);
                n.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(n, 1);
                g.Children.Add(n);
                var st = U.Sub("기다리는 중", 12.5);
                st.Margin = new Thickness(12, 0, 0, 0);
                Grid.SetColumn(st, 2);
                g.Children.Add(st);
                _status[a] = st;
                list.Children.Add(g);
            }
            Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            AddButton("나머지 건너뛰기", "Pill", x => { _cts.Cancel(); });
            Loaded += (s, e) => Start();
            Closing += (s, e) => { if (_running) _cts.Cancel(); };
        }

        private void Set(InstalledApp a, string text, Color? c = null)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                TextBlock t;
                if (!_status.TryGetValue(a, out t)) return;
                t.Text = text;
                t.Foreground = Theme.B(c ?? Theme.Sub);
                t.FontWeight = c == null ? FontWeights.Normal : FontWeights.Bold;
            }));
        }

        private void Start()
        {
            _running = true;
            Task.Run(() =>
            {
                try
                {
                    if (Env.IsAdmin && Settings.RestorePointFirst && !_w.S.Demo)
                    {
                        if (_apps.Count > 0) Set(_apps[0], "복원 지점 만드는 중");
                        var err = RestorePoint.Create("깃털클리너 — 프로그램 삭제 전");
                        if (err == null) History.Add(new HistoryEntry { Kind = "복원 지점", Title = "프로그램 삭제 전 복원 지점", Detail = string.Join(", ", _apps.Select(a => a.Name).Take(5)) });
                        else Log.Write("복원 지점: " + err);
                    }
                    foreach (var a in _apps)
                    {
                        if (_cts.IsCancellationRequested) { Set(a, "건너뜀"); continue; }
                        Set(a, "지우는 중", Theme.AccentDeep);
                        var app = a;
                        string r = _w.S.Demo ? "삭제 완료" : Uninstaller.Run(a, _quiet, _cts.Token, s => Set(app, s, Theme.AccentDeep));
                        bool ok = r == "삭제 완료" || r == "목록에서 정리함";
                        Set(a, r, ok ? Theme.Ok : (r.StartsWith("실패") ? Theme.Danger : Theme.Warn));
                        if (ok)
                        {
                            _removed.Add(a);
                            History.Add(new HistoryEntry { Kind = "프로그램 삭제", Title = a.Name, Detail = string.Join(" · ", new[] { a.Publisher, a.Version.Length > 0 ? "v" + a.Version : null }.Where(x => !string.IsNullOrEmpty(x))), Freed = a.Size });
                        }
                    }
                }
                catch (Exception ex) { Log.Write("제거 실패: " + ex); }
                List<Leftovers.Item> left = new List<Leftovers.Item>();
                try
                {
                    var still = (_w.S.Apps ?? new List<InstalledApp>()).Where(x => !_removed.Contains(x)).ToList();
                    foreach (var a in _removed.Where(x => !x.IsStoreApp && !x.IsOrphan)) left.AddRange(Leftovers.Find(a, still));
                    left = left.GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
                }
                catch (Exception ex) { Log.Write("남은 폴더 찾기 실패: " + ex.Message); }
                Dispatcher.BeginInvoke(new Action(() => Done(left)));
            });
        }

        private void Done(List<Leftovers.Item> left)
        {
            _running = false;
            bool allOk = _removed.Count == _apps.Count;
            SetTitle(_removed.Count == 0 ? "지운 프로그램이 없어요" : allOk ? "다 지웠어요" : "지우기를 마쳤어요");
            Buttons.Children.Clear();
            if (left.Count > 0)
            {
                var h = U.T("남은 폴더 " + left.Count + "개 · " + Fmt.Size(left.Sum(x => x.Size)), 14, FontWeights.Bold);
                h.Margin = new Thickness(0, 16, 0, 4);
                Body.Children.Add(h);
                Body.Children.Add(U.Sub("지운 프로그램과 이름이 똑같은 폴더만 찾았어요. 다른 프로그램이 쓰는 폴더는 뺐고, 휴지통으로 보내요.", 12.5, true));
                var list = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                foreach (var it in left)
                {
                    var item = it;
                    var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var c = U.Check(true, v => item.Checked = v, null);
                    var t = U.T(it.Path, 12.5);
                    t.TextTrimming = TextTrimming.CharacterEllipsis;
                    t.ToolTip = it.Path;
                    c.Content = t;
                    g.Children.Add(c);
                    var sz = U.Sub(Fmt.Size(it.Size), 12.5);
                    sz.Margin = new Thickness(10, 0, 0, 0);
                    Grid.SetColumn(sz, 1);
                    g.Children.Add(sz);
                    list.Children.Add(g);
                }
                Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                AddButton("남겨 두기", "Pill", x => x.Close(true));
                AddButton("휴지통으로", "Danger", x =>
                {
                    var pick = left.Where(i => i.Checked).ToList();
                    if (pick.Count > 0 && !_w.S.Demo)
                    {
                        Files.ToRecycleBin(pick.Select(i => i.Path).ToList());
                        foreach (var i in pick.Where(i => !Directory.Exists(i.Path)))
                            History.Add(new HistoryEntry { Kind = "남은 폴더", Title = Path.GetFileName(i.Path.TrimEnd('\\')), Detail = i.Path, Freed = i.Size, ToRecycle = true });
                    }
                    x.Close(true);
                });
            }
            else
            {
                var t = U.Sub(_removed.Count > 0 ? "남은 폴더 없이 깔끔하게 지워졌어요." : "지운 프로그램이 없어요.", 12.5);
                t.Margin = new Thickness(0, 14, 0, 0);
                Body.Children.Add(t);
                AddButton("닫기", "Primary", x => x.Close(true));
            }
            if (_removed.Count > 0) _w.S.LastNote = "프로그램 " + _removed.Count + "개를 지웠어요" + (_removed.Sum(a => a.Size) > 0 ? " — " + Fmt.Size(_removed.Sum(a => a.Size)) + " 확보" : "");
        }

        /// <summary>화면 점검용 — 끝난 모습을 바로 보여 줌</summary>
        public void ShowDoneForSmoke(List<Leftovers.Item> left)
        {
            foreach (var a in _apps) { _status[a].Text = "삭제 완료"; _status[a].Foreground = Theme.B(Theme.Ok); _status[a].FontWeight = FontWeights.Bold; }
            _removed.AddRange(_apps);
            Done(left);
        }
    }
}
