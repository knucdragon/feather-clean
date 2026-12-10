using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FeatherClean.Core;
using FeatherClean.Pages;

namespace FeatherClean.Ui
{
    public sealed class MainWindow : Window
    {
        public readonly AppState S;
        private readonly Grid _content = new Grid();
        private readonly StackPanel _nav = new StackPanel();
        private readonly Dictionary<string, PageBase> _pages = new Dictionary<string, PageBase>();
        private PageBase _current;
        private Border _sidebar;
        private ScrollViewer _navScroll;
        private bool _renderQueued;

        public static readonly string[] Order = { "home", "clean", "space", "startup", "running", "menu", "apps", "updates", "security", "browser", "history" };
        // 왼쪽 메뉴 묶음 — 하려는 일 기준 (공간을 비우고 싶다 / 빠르게 하고 싶다 / 프로그램을 정리하고 싶다)
        private static readonly Dictionary<string, string> Sections = new Dictionary<string, string>
        {
            { "clean", "공간 비우기" }, { "startup", "빠르게 하기" }, { "apps", "프로그램" }, { "history", "" },
        };

        public MainWindow(AppState state, string startPage)
        {
            S = state;
            Title = "깃털클리너";
            Width = 1240;
            Height = 820;
            MinWidth = 980;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            FontFamily = Theme.Body;
            try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/FeatherClean;component/res/app.ico")); } catch { }
            Dialog.OwnerWindow = this;

            _pages["home"] = new HomePage(this);
            _pages["clean"] = new CleanPage(this);
            _pages["apps"] = new AppsPage(this);
            _pages["security"] = new SecurityPage(this);
            _pages["updates"] = new UpdatesPage(this);
            _pages["menu"] = new MenuPage(this);
            _pages["browser"] = new BrowserPage(this);
            _pages["running"] = new RunningPage(this);
            _pages["startup"] = new StartupPage(this);
            _pages["space"] = new SpacePage(this);
            _pages["history"] = new HistoryPage(this);

            BuildShell();
            S.Changed += QueueRender;
            S.ProgressChanged += () => { if (_current != null) _current.OnProgress(); };
            SourceInitialized += (s, e) => DarkTitleBar();
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.F5 && _current != null) { e.Handled = true; U.Safe(_current.Refresh); }
            };
            Navigate(Order.Contains(startPage) ? startPage : "home");
        }

        /// <summary>제목 줄도 어두운 모드에 맞춤</summary>
        private void DarkTitleBar()
        {
            try
            {
                var h = new WindowInteropHelper(this).Handle;
                int v = Theme.Dark ? 1 : 0;
                Native.DwmSetWindowAttribute(h, 20, ref v, 4);
            }
            catch { }
        }

        private static void Detach(FrameworkElement e)
        {
            var p = e.Parent as Panel;
            if (p != null) p.Children.Remove(e);
            var d = e.Parent as Decorator;
            if (d != null) d.Child = null;
        }

        public void BuildShell()
        {
            // 테마를 바꿔 다시 만들 때 이전 틀에서 떼어 냄 (안 그러면 '이미 다른 요소의 자식' 오류)
            Detach(_nav);
            Detach(_content);
            Background = Theme.B(Theme.Back);
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var side = new DockPanel { LastChildFill = true };
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 22, 12, 22) };
            var logo = Emo.Img("m-happy", 38);
            try
            {
                var bi = new BitmapImage(new Uri("pack://application:,,,/FeatherClean;component/res/icon-128.png"));
                logo = new Image { Source = bi, Width = 38, Height = 38 };
                RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            }
            catch { }
            logo.Margin = new Thickness(0, 0, 10, 0);
            brand.Children.Add(logo);
            var bt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bt.Children.Add(U.TitleText("깃털클리너", 20));
            bt.Children.Add(U.Sub("가볍고 빠르게, 광고 없이", 11.5));
            brand.Children.Add(bt);
            DockPanel.SetDock(brand, Dock.Top);
            side.Children.Add(brand);

            var bottom = new StackPanel { Margin = new Thickness(14, 0, 14, 16) };
            if (!Env.IsAdmin)
            {
                var adm = new StackPanel();
                adm.Children.Add(U.H(Emo.Img("key", 16), U.M(U.T("일반 권한으로 실행 중", 12.5, FontWeights.SemiBold), 6, 0, 0, 0)));
                var d = U.Sub("윈도우 임시 파일, 서비스, 모든 사용자 항목은 관리자 권한이 있어야 정리돼요.", 11.5, true);
                d.MaxHeight = 60;
                d.Margin = new Thickness(0, 4, 0, 8);
                adm.Children.Add(d);
                var b = U.Btn("관리자 권한으로 다시 열기", RelaunchAdmin, "Soft");
                b.FontSize = 12;
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                adm.Children.Add(b);
                bottom.Children.Add(new Border { Background = Theme.B(Theme.Back), CornerRadius = new CornerRadius(14), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 10), Child = adm });
            }
            else bottom.Children.Add(U.M(U.Chip("관리자 권한으로 실행 중", Theme.Ok, Theme.OkSoft, "key"), 4, 0, 0, 10));
            var themeRow = new StackPanel { Orientation = Orientation.Horizontal };
            themeRow.Children.Add(ThemeBtn("자동", "auto"));
            themeRow.Children.Add(ThemeBtn("밝게", "light"));
            themeRow.Children.Add(ThemeBtn("어둡게", "dark"));
            bottom.Children.Add(themeRow);
            var ver = U.Sub("깃털x · v" + Version, 11);
            ver.Margin = new Thickness(4, 8, 0, 0);
            bottom.Children.Add(ver);
            DockPanel.SetDock(bottom, Dock.Bottom);
            side.Children.Add(bottom);

            // 메뉴가 많아 창이 낮으면 메뉴만 스크롤 (아래 권한·테마 줄은 늘 보이게)
            _nav.Margin = new Thickness(12, 0, 12, 8);
            if (_navScroll != null) _navScroll.Content = null;
            _navScroll = new ScrollViewer { Content = _nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            side.Children.Add(_navScroll);

            _sidebar = new Border { Background = Theme.B(Theme.Paper), BorderBrush = Theme.B(Theme.Line), BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
            root.Children.Add(_sidebar);
            Grid.SetColumn(_content, 1);
            root.Children.Add(_content);
            Content = root;
        }

        public static string Version
        {
            get
            {
                var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        private Button ThemeBtn(string text, string mode)
        {
            var on = Settings.Theme == mode;
            var b = U.Btn(text, () => { Settings.Theme = mode; Theme.Init(mode); RebuildAll(); }, on ? "Soft" : "Ghost");
            b.FontSize = 12;
            b.Padding = new Thickness(10, 5, 10, 5);
            b.Margin = new Thickness(0, 0, 4, 0);
            return b;
        }

        public void RebuildAll()
        {
            BuildShell();
            DarkTitleBar();
            var id = _current == null ? "home" : _current.Id;
            _current = null;
            Navigate(id);
        }

        private void RelaunchAdmin()
        {
            var page = _current == null ? "home" : _current.Id;
            if (Env.RelaunchAsAdmin("/page=" + page)) Application.Current.Shutdown();
            else Ask.Info("관리자 권한으로 열지 못했어요", "사용자 계정 컨트롤 창에서 '아니요'를 누르면 지금 권한 그대로 계속 써요.");
        }

        /// <summary>관리자 권한이 필요한 작업 앞에서 물어봄. 계속 진행해도 되면 true</summary>
        public bool NeedAdmin(string what)
        {
            if (Env.IsAdmin) return true;
            var go = Ask.Confirm("key", "관리자 권한이 필요해요", what + "에는 관리자 권한이 필요해요. 깃털클리너를 관리자 권한으로 다시 열까요?", null, "다시 열기", false,
                "다시 열면 지금 화면에서 이어서 할 수 있어요. '취소'를 누르면 이 작업만 건너뛰어요.");
            if (go) RelaunchAdmin();
            return false;
        }

        public void Navigate(string id)
        {
            PageBase p;
            if (!_pages.TryGetValue(id, out p)) return;
            if (_current != p) p.ResetScroll();
            _current = p;
            RenderNav();
            Render();
        }

        public string CurrentId { get { return _current == null ? "" : _current.Id; } }

        private void QueueRender()
        {
            if (_renderQueued) return;
            _renderQueued = true;
            Dispatcher.BeginInvoke(new Action(() => { _renderQueued = false; RenderNav(); Render(); }), System.Windows.Threading.DispatcherPriority.Background);
        }

        public void Render()
        {
            if (_current == null) return;
            FrameworkElement el;
            try { el = _current.Build(); }
            catch (Exception ex)
            {
                Log.Write("화면 그리기 오류 " + _current.Id + ": " + ex);
                el = U.Empty("m-sleepy", "화면을 그리지 못했어요", ex.Message);
            }
            _content.Children.Clear();
            _content.Children.Add(el);
        }

        private void RenderNav()
        {
            _nav.Children.Clear();
            foreach (var id in Order)
            {
                string sec;
                if (Sections.TryGetValue(id, out sec))
                {
                    if (sec.Length > 0)
                    {
                        var h = U.T(sec, 11.5, FontWeights.Bold, Theme.B(Theme.Faint));
                        h.Margin = new Thickness(12, 12, 0, 3);
                        _nav.Children.Add(h);
                    }
                    else _nav.Children.Add(new Border { Height = 1, Background = Theme.B(Theme.Line), Margin = new Thickness(10, 12, 10, 10) });
                }
                var p = _pages[id];
                _nav.Children.Add(NavItem(p, _current == p));
            }
        }

        private UIElement NavItem(PageBase p, bool selected)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var im = Emo.Img(p.Emoji, 22);
            im.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(im);
            var t = U.T(p.Label, 14, selected ? FontWeights.Bold : FontWeights.SemiBold, Theme.B(selected ? Theme.AccentDeep : Theme.Ink));
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            var badge = p.Badge;
            if (!string.IsNullOrEmpty(badge))
            {
                var bb = new Border { Background = Theme.B(selected ? Theme.Accent : Theme.Hover), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 2), Child = U.T(badge, 11.5, FontWeights.Bold, Theme.B(selected ? (Theme.Dark ? Theme.Back : Colors.White) : Theme.Sub)) };
                Grid.SetColumn(bb, 2);
                g.Children.Add(bb);
            }
            var b = new Border
            {
                Child = g,
                Padding = new Thickness(12, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 2),
                CornerRadius = new CornerRadius(12),
                Background = selected ? Theme.B(Theme.AccentSoft) : Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = p.Tip,
            };
            if (!selected)
            {
                b.MouseEnter += (s, e) => b.Background = Theme.B(Theme.Hover);
                b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            }
            b.MouseLeftButtonUp += (s, e) => Navigate(p.Id);
            return b;
        }
    }
}
