using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>홈 — 한눈 점검: 정리 가능 용량·지워도 되는 프로그램·켜질 때·떠 있는 것, 느린 이유, PC 정보</summary>
    public sealed class HomePage : PageBase
    {
        public HomePage(MainWindow w) : base(w) { }
        public override string Id { get { return "home"; } }
        public override string Emoji { get { return "house"; } }
        public override string Label { get { return "홈"; } }

        public override FrameworkElement Build()
        {
            bool busy = S.ScanningApps || S.ScanningStartup || S.ScanningJunk || S.ScanningRunning;
            var head = U.PageHead(busy ? "m-search" : "m-happy",
                busy ? "PC를 살펴보는 중이에요" : "PC를 살펴봤어요",
                busy ? "프로그램·켜질 때·임시 파일을 차례로 확인함 — 끝나는 대로 아래 칸이 채워짐" : "점수 대신 숫자로 보여 드림. 누르면 해당 화면으로 감",
                U.GlyphBtn(Emo.GRefresh, () => { S.ScanAll(); }, "다시 살펴보기"));

            var body = new StackPanel();
            if (!string.IsNullOrEmpty(S.LastNote))
                body.Children.Add(U.Banner("party", S.LastNote, Theme.Ok, Theme.OkSoft, U.Btn("닫기", () => { S.LastNote = null; W.Render(); }, "Ghost")));

            // 요약 카드 4장
            var grid = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 0, -6, 0) };
            grid.Children.Add(Stat("broom", "청소", S.ScanningJunk ? null : Fmt.Size(S.JunkAll), "정리하면 확보되는 공간", "clean"));
            grid.Children.Add(Stat("package", "프로그램", S.ScanningApps ? null : S.AppsRemovable + "개",
                S.SecurityModules > 0 ? "지워도 되는 프로그램 · 은행 보안 " + S.SecurityModules + "개" : "지워도 되는 프로그램", "apps"));
            grid.Children.Add(Stat("rocket", "켜질 때", S.ScanningStartup ? null : S.StartupOn + "개", "켜짐 · 끄기 권장 " + S.StartupRecommended + "개", "startup"));
            var ram = S.Info == null ? null : Fmt.Size(S.Info.RamTotal - S.Info.RamFree);
            var top = S.Running == null ? null : S.Running.OrderByDescending(r => r.Memory).FirstOrDefault();
            grid.Children.Add(Stat("memory", "떠 있는 프로그램", S.ScanningRunning || S.Running == null ? null : S.Running.Count + "개",
                ram == null ? "메모리 사용량" : "메모리 " + ram + (top != null ? " · 가장 큼 " + top.Name : ""), "running"));
            body.Children.Add(grid);

            // 추천대로 한 번에 정리
            var cta = Columns(Auto, Star(), Auto);
            var ctaImg = Emo.Img("sparkles", 44);
            ctaImg.Margin = new Thickness(0, 0, 16, 0);
            cta.Children.Add(ctaImg);
            var ctaText = U.V(U.TitleText("추천대로 한 번에 정리", 18),
                U.M(U.Sub("안전한 청소 항목과 '끄기 권장' 시작프로그램만 골라 목록을 먼저 보여 줌 — 개인 파일은 휴지통으로, 끈 것은 다시 켤 수 있음", 13, true), 0, 4, 0, 0));
            cta.Children.Add(At(ctaText, 1));
            var go = U.Btn("목록 보고 정리하기", () => Recommend.Run(W), "Primary");
            go.IsEnabled = !busy;
            go.VerticalAlignment = VerticalAlignment.Center;
            go.Margin = new Thickness(16, 0, 0, 0);
            cta.Children.Add(At(go, 2));
            var ctaCard = U.Card(cta, 20);
            ctaCard.Margin = new Thickness(0, 14, 0, 0);
            ctaCard.Background = Theme.B(Theme.Dark ? Theme.AccentSoft : Theme.Hex("#F3F5FF"));
            ctaCard.BorderBrush = Theme.B(Theme.AccentSoft);
            body.Children.Add(ctaCard);

            // 아래: 진단(왼쪽) + PC 정보(오른쪽)
            var bottom = Columns(Star(1.15), Px(16), Star(1));
            bottom.Margin = new Thickness(0, 14, 0, 0);
            bottom.Children.Add(FindingsCard());
            bottom.Children.Add(At(InfoCard(), 2));
            body.Children.Add(bottom);

            // 도구
            body.Children.Add(GroupHead("도구"));
            var tools = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 0, -6, 0) };
            tools.Children.Add(Tool("bank", "샌드박스에서 은행·공공 사이트", "보안 프로그램을 PC에 깔지 않고 씀", () => SandboxDialog.Open(W)));
            tools.Children.Add(Tool("pages", "중복 파일 찾기", "같은 내용의 사본을 찾아 휴지통으로", () => { SpacePage.Tab = 2; W.Navigate("space"); }));
            tools.Children.Add(Tool("chart", "큰 파일·폴더 보기", "무엇이 공간을 차지하는지", () => { SpacePage.Tab = 0; W.Navigate("space"); }));
            body.Children.Add(tools);

            return Frame(head, body);
        }

        private FrameworkElement Stat(string emoji, string title, string value, string sub, string go)
        {
            var v = new StackPanel();
            v.Children.Add(U.H(Emo.Img(emoji, 24), U.M(U.T(title, 13.5, FontWeights.Bold, Theme.B(Theme.Sub)), 8, 0, 0, 0)));
            if (value == null) v.Children.Add(U.M(U.Busy("확인 중"), 0, 14, 0, 8));
            else
            {
                var big = U.TitleText(value, 28);
                big.Margin = new Thickness(0, 12, 0, 2);
                v.Children.Add(big);
            }
            var s = U.Sub(sub, 12.5);
            s.TextTrimming = TextTrimming.CharacterEllipsis;
            v.Children.Add(s);
            var card = U.Card(v, 18);
            card.Margin = new Thickness(6);
            card.Cursor = Cursors.Hand;
            card.MouseEnter += (a, b) => card.BorderBrush = Theme.B(Theme.Accent);
            card.MouseLeave += (a, b) => card.BorderBrush = Theme.B(Theme.Line);
            card.MouseLeftButtonUp += (a, b) => W.Navigate(go);
            return card;
        }

        private FrameworkElement Tool(string emoji, string title, string sub, Action click)
        {
            var g = Columns(Auto, Star());
            var im = Emo.Img(emoji, 30);
            im.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(im);
            g.Children.Add(At(U.V(U.T(title, 13.5, FontWeights.Bold), U.M(U.Sub(sub, 12), 0, 3, 0, 0)), 1));
            var card = U.Card(g, 14);
            card.Margin = new Thickness(6);
            card.Cursor = Cursors.Hand;
            card.MouseEnter += (a, b) => card.BorderBrush = Theme.B(Theme.Accent);
            card.MouseLeave += (a, b) => card.BorderBrush = Theme.B(Theme.Line);
            card.MouseLeftButtonUp += (a, b) => U.Safe(click);
            return card;
        }

        private FrameworkElement FindingsCard()
        {
            var v = new StackPanel();
            v.Children.Add(U.H(Emo.Img("snail", 22), U.M(U.Bold("느려지는 이유", 15), 8, 0, 0, 0)));
            var list = S.Findings();
            if (list.Count == 0) v.Children.Add(U.M(U.Busy("확인 중"), 0, 12, 0, 0));
            foreach (var f in list)
            {
                var row = Columns(Px(18), Star(), Auto);
                row.Margin = new Thickness(0, 12, 0, 0);
                var dot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0) };
                dot.Fill = Theme.B(f.Level == Level.Danger ? Theme.Danger : f.Level == Level.Warn ? Theme.Warn : f.Level == Level.Good ? Theme.Ok : Theme.Accent);
                row.Children.Add(dot);
                row.Children.Add(At(U.V(U.T(f.Title, 13.5, FontWeights.SemiBold), U.M(U.Sub(f.Detail, 12.5, true), 0, 3, 0, 0)), 1));
                if (f.Action != null)
                {
                    var target = f.Action;
                    var b = U.Btn(f.ActionText ?? "보기", () =>
                    {
                        if (target == "power") Shell.Open("ms-settings:powersleep");
                        else W.Navigate(target);
                    }, "Ghost");
                    b.FontSize = 12;
                    b.Foreground = Theme.B(Theme.AccentDeep);
                    b.VerticalAlignment = VerticalAlignment.Top;
                    row.Children.Add(At(b, 2));
                }
                v.Children.Add(row);
            }
            return U.Card(v, 20);
        }

        private FrameworkElement InfoCard()
        {
            var v = new StackPanel();
            v.Children.Add(U.H(Emo.Img("desktop", 22), U.M(U.Bold("이 PC", 15), 8, 0, 0, 0)));
            var i = S.Info;
            if (i == null) { v.Children.Add(U.M(U.Busy("확인 중"), 0, 12, 0, 0)); return U.Card(v, 20); }
            Action<string, string> line = (k, val) =>
            {
                if (string.IsNullOrEmpty(val)) return;
                var g = Columns(Px(78), Star());
                g.Margin = new Thickness(0, 9, 0, 0);
                g.Children.Add(U.Sub(k, 12.5));
                var t = U.T(val, 12.5, FontWeights.SemiBold, null, true);
                g.Children.Add(At(t, 1));
                v.Children.Add(g);
            };
            line("윈도", (i.Os + " " + i.OsVersion).Trim());
            line("CPU", i.Cpu + (i.Cores > 0 ? " · " + i.Cores + "스레드" : ""));
            line("메모리", Fmt.Size(i.RamTotal) + " · 사용 " + i.RamLoad + "%");
            line("그래픽", i.Gpu);
            line("메인보드", i.Board);
            line("가동 시간", Fmt.Duration(i.Uptime));
            line("전원", i.PowerPlan);
            foreach (var d in i.Drives)
            {
                var g = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
                var top = Columns(Star(), Auto);
                top.Children.Add(U.H(U.T(d.Letter + (string.IsNullOrEmpty(d.Label) ? "" : " " + d.Label), 12.5, FontWeights.SemiBold),
                    d.Kind.Length > 0 ? U.M(U.Chip(d.Kind, d.Ssd == true ? Theme.Ok : Theme.Warn, d.Ssd == true ? Theme.OkSoft : Theme.WarnSoft), 6, 0, 0, 0) : null));
                top.Children.Add(At(U.Sub("여유 " + Fmt.Size(d.Free) + " / " + Fmt.Size(d.Total), 12), 1));
                g.Children.Add(top);
                var c = d.FreeRatio < 0.10 ? Theme.Danger : d.FreeRatio < 0.15 ? Theme.Warn : Theme.Accent;
                g.Children.Add(U.M(U.Bar(d.UsedRatio, c, 8), 0, 6, 0, 0));
                v.Children.Add(g);
            }
            return U.Card(v, 20);
        }
    }
}
