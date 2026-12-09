using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using FeatherClean.Core;

namespace FeatherClean.Ui
{
    /// <summary>화면 조각을 짧게 만드는 도우미</summary>
    public static class U
    {
        public static TextBlock T(string text, double size = 13, FontWeight? weight = null, Brush fg = null, bool wrap = false)
        {
            return new TextBlock
            {
                Text = text ?? "",
                FontSize = size,
                FontWeight = weight ?? FontWeights.Normal,
                Foreground = fg ?? Theme.B(Theme.Ink),
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public static TextBlock Sub(string text, double size = 12.5, bool wrap = false) { return T(text, size, null, Theme.B(Theme.Sub), wrap); }
        public static TextBlock Bold(string text, double size = 14) { return T(text, size, FontWeights.Bold); }

        public static TextBlock TitleText(string text, double size = 22)
        {
            return new TextBlock { Text = text, FontFamily = Theme.Title, FontSize = size, FontWeight = FontWeights.ExtraBold, Foreground = Theme.B(Theme.Ink), VerticalAlignment = VerticalAlignment.Center };
        }

        /// <summary>화면 머리: 토스페이스 그림 + 페이퍼로지 제목 + 설명</summary>
        public static FrameworkElement PageHead(string emoji, string title, string desc, UIElement right = null)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 18) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var img = Emo.Img(emoji, 40);
            img.Margin = new Thickness(0, 0, 14, 0);
            g.Children.Add(img);
            var v = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            v.Children.Add(TitleText(title, 24));
            if (!string.IsNullOrEmpty(desc)) { var d = Sub(desc, 13, true); d.Margin = new Thickness(0, 4, 0, 0); v.Children.Add(d); }
            Grid.SetColumn(v, 1);
            g.Children.Add(v);
            if (right != null) { Grid.SetColumn(right, 2); g.Children.Add(right); }
            return g;
        }

        public static Border Card(UIElement child, double pad = 18, double radius = 16)
        {
            return new Border
            {
                Background = Theme.B(Theme.Paper),
                BorderBrush = Theme.B(Theme.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius),
                Padding = new Thickness(pad),
                Child = child,
            };
        }

        public static StackPanel H(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var i in items) if (i != null) p.Children.Add(i);
            return p;
        }

        public static StackPanel V(params UIElement[] items)
        {
            var p = new StackPanel();
            foreach (var i in items) if (i != null) p.Children.Add(i);
            return p;
        }

        public static FrameworkElement Gap(double w, double h = 0) { return new Border { Width = w, Height = h }; }

        public static T M<T>(T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }

        public static void Style(FrameworkElement e, string key)
        {
            if (key == null || Application.Current == null) return;
            var s = Application.Current.TryFindResource(key) as Style;
            if (s != null) e.Style = s;
        }

        /// <summary>단추 (style: Primary · Danger · Soft · Pill · Ghost · null)</summary>
        public static Button Btn(string text, Action click, string style = null, string emoji = null, string tip = null)
        {
            var b = new Button { ToolTip = tip };
            Style(b, style);
            if (emoji != null)
            {
                var p = new StackPanel { Orientation = Orientation.Horizontal };
                var im = Emo.Img(emoji, 16);
                im.Margin = new Thickness(0, 0, text.Length > 0 ? 6 : 0, 0);
                p.Children.Add(im);
                if (text.Length > 0) p.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
                b.Content = p;
            }
            else b.Content = text;
            b.Click += (s, e) => Safe(click);
            return b;
        }

        /// <summary>단색 아이콘 단추 (검색·새로 고침 등)</summary>
        public static Button GlyphBtn(string glyph, Action click, string tip, double size = 34)
        {
            var b = new Button { ToolTip = tip, Width = size, Height = size, Padding = new Thickness(0), Content = Emo.Glyph(glyph, 14, Theme.B(Theme.Sub)) };
            Style(b, "Ghost");
            b.Padding = new Thickness(0);
            b.Click += (s, e) => Safe(click);
            return b;
        }

        public static void Safe(Action a)
        {
            try { if (a != null) a(); }
            catch (Exception ex)
            {
                Log.Write("화면 오류: " + ex);
                Ask.Info("문제가 생겼어요", ex.Message);
            }
        }

        /// <summary>작은 알약 꼬리표</summary>
        public static Border Chip(string text, Color fg, Color bg, string emoji = null, double size = 11.5)
        {
            UIElement content = T(text, size, FontWeights.SemiBold, Theme.B(fg));
            if (emoji != null)
            {
                var im = Emo.Img(emoji, 13);
                im.Margin = new Thickness(0, 0, 4, 0);
                content = H(im, content);
            }
            return new Border
            {
                Background = Theme.B(bg),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = content,
            };
        }

        /// <summary>삭제 순위 꼬리표</summary>
        public static Border PriorityChip(int p, bool startup = false)
        {
            var text = startup ? Kb.StartupPriorityLabel(p) : Kb.AppPriorityLabel(p);
            Border c;
            switch (p)
            {
                case 1: c = Chip(text, Theme.Danger, Theme.DangerSoft); break;
                case 2: c = Chip(text, Theme.Warn, Theme.WarnSoft); break;
                case 3: c = Chip(text, Theme.AccentDeep, Theme.AccentSoft); break;
                case 4: c = Chip(text, Theme.Violet, Theme.VioletSoft); break;
                case 5: c = Chip(text, Theme.Sub, Theme.Hover); break;
                case 9: c = Chip(text, Theme.Ok, Theme.OkSoft); break;
                default: c = Chip(text, Theme.Faint, Theme.Hover); break;
            }
            c.ToolTip = startup ? Kb.StartupPriorityHelp(p) : Kb.AppPriorityHelp(p);
            return c;
        }

        public static Border AdminChip() { return Chip("관리자", Theme.Sub, Theme.Hover, "key", 11); }
        public static Border SecurityChip() { return Chip("은행·공공 보안", Theme.Mint, Theme.MintSoft, "bank", 11); }

        /// <summary>가로 막대 (용량 비율)</summary>
        public static FrameworkElement Bar(double ratio, Color fill, double height = 8, double width = double.NaN)
        {
            ratio = Fmt.Clamp(ratio, 0, 1);
            var g = new Grid { Height = height, Width = width, VerticalAlignment = VerticalAlignment.Center };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, ratio), GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1 - ratio), GridUnitType.Star) });
            var track = new Border { Background = Theme.B(Theme.Track), CornerRadius = new CornerRadius(height / 2) };
            Grid.SetColumnSpan(track, 2);
            g.Children.Add(track);
            if (ratio > 0.002) g.Children.Add(new Border { Background = Theme.B(fill), CornerRadius = new CornerRadius(height / 2) });
            return g;
        }

        public static CheckBox Check(bool on, Action<bool> changed, string text = null)
        {
            var c = new CheckBox { IsChecked = on, Content = text };
            c.Checked += (s, e) => changed(true);
            c.Unchecked += (s, e) => changed(false);
            return c;
        }

        public static CheckBox Switch(string text, bool on, Action<bool> changed)
        {
            var c = new CheckBox { IsChecked = on, Content = text == null ? null : T(text, 13.5) };
            Style(c, "Switch");
            c.Checked += (s, e) => Safe(() => changed(true));
            c.Unchecked += (s, e) => Safe(() => changed(false));
            return c;
        }

        /// <summary>
        /// 프로그램 설명 두 줄 — 무엇인지(role) + 지우거나 끄면 어떻게 되는지(impact).
        /// impact 맨 앞 '⚠'는 주의 색과 경고 그림으로 바꿔 보여 줌
        /// </summary>
        public static FrameworkElement Explain(string role, string impact, double size = 12.5)
        {
            var v = new StackPanel { Margin = new Thickness(0, 5, 0, 0) };
            if (!string.IsNullOrEmpty(role)) v.Children.Add(T(role, size, null, Theme.B(Theme.Ink), true));
            if (string.IsNullOrEmpty(impact)) return v;
            bool warn = impact.StartsWith("⚠");
            var text = warn ? impact.TrimStart('⚠', ' ') : impact;
            var t = T(text, size, warn ? FontWeights.SemiBold : (FontWeight?)null, Theme.B(warn ? Theme.Warn : Theme.Sub), true);
            var row = new DockPanel { Margin = new Thickness(0, string.IsNullOrEmpty(role) ? 0 : 2, 0, 0) };
            var mark = warn ? Emo.Img("warn", size + 1) : Emo.Glyph("\uE76C", size - 3, Theme.B(Theme.Faint));
            mark.Margin = new Thickness(0, warn ? 1 : 4, 5, 0);
            mark.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(mark, Dock.Left);
            row.Children.Add(mark);
            row.Children.Add(t);
            v.Children.Add(row);
            return v;
        }

        /// <summary>목록 한 줄 (마우스를 올리면 살짝 칠함)</summary>
        public static Border Row(UIElement child, Action doubleClick = null, double pad = 12, Action click = null)
        {
            var b = new Border { Child = child, Padding = new Thickness(pad, 10, pad, 10), CornerRadius = new CornerRadius(12), Background = Brushes.Transparent };
            b.MouseEnter += (s, e) => b.Background = Theme.B(Theme.Hover);
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            if (doubleClick != null)
                b.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2 && !OnControl(e.OriginalSource as DependencyObject, b)) Safe(doubleClick); };
            if (click != null)
            {
                // 줄 아무 곳이나 눌러도 고르기 (단추·체크 상자 위를 누른 것은 그 컨트롤이 처리)
                b.Cursor = Cursors.Hand;
                b.MouseLeftButtonUp += (s, e) => { if (!OnControl(e.OriginalSource as DependencyObject, b)) { e.Handled = true; Safe(click); } };
            }
            return b;
        }

        private static bool OnControl(DependencyObject d, DependencyObject stop)
        {
            while (d != null && d != stop)
            {
                if (d is System.Windows.Controls.Primitives.ButtonBase || d is TextBox) return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        public static Rectangle Divider(double margin = 8)
        {
            return new Rectangle { Height = 1, Fill = Theme.B(Theme.Line), Margin = new Thickness(0, margin, 0, margin) };
        }

        /// <summary>깃털이 + 큰 글 + 설명 (빈 화면·끝남)</summary>
        public static FrameworkElement Empty(string mascot, string title, string desc, UIElement action = null)
        {
            var v = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 36, 0, 36) };
            var img = Emo.Img(mascot, 120);
            img.HorizontalAlignment = HorizontalAlignment.Center;
            v.Children.Add(img);
            var t = TitleText(title, 20);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 12, 0, 6);
            v.Children.Add(t);
            if (!string.IsNullOrEmpty(desc))
            {
                var d = Sub(desc, 13, true);
                d.TextAlignment = TextAlignment.Center;
                d.HorizontalAlignment = HorizontalAlignment.Center;
                d.MaxWidth = 460;
                v.Children.Add(d);
            }
            if (action != null)
            {
                var fe = action as FrameworkElement;
                if (fe != null) { fe.HorizontalAlignment = HorizontalAlignment.Center; fe.Margin = new Thickness(0, 16, 0, 0); }
                v.Children.Add(action);
            }
            return v;
        }

        /// <summary>안내 띠 (정보·성공·주의)</summary>
        public static Border Banner(string emoji, string text, Color fg, Color bg, UIElement action = null)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var im = Emo.Img(emoji, 20);
            im.Margin = new Thickness(0, 0, 10, 0);
            g.Children.Add(im);
            var t = T(text, 13, FontWeights.SemiBold, Theme.B(fg), true);
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            if (action != null) { Grid.SetColumn(action, 2); g.Children.Add(action); }
            return new Border { Background = Theme.B(bg), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10, 10, 10), Margin = new Thickness(0, 0, 0, 14), Child = g };
        }

        /// <summary>도는 고리 (기다리는 중) — 윈도 기본 진행 막대 대신 우리 색으로</summary>
        public static FrameworkElement Spinner(double size = 22)
        {
            var arc = new Path
            {
                Data = Geometry.Parse("M 2,11 A 9,9 0 1 1 11,20"),
                Stroke = Theme.B(Theme.Accent), StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Width = 22, Height = 22, Stretch = Stretch.None,
            };
            var box = new Viewbox { Width = size, Height = size, Child = new Grid { Width = 22, Height = 22, Children = { new Ellipse { Width = 18, Height = 18, Stroke = Theme.B(Theme.Track), StrokeThickness = 2.6 }, arc } } };
            var rt = new RotateTransform(0, 11, 11);
            arc.RenderTransform = rt;
            var anim = new System.Windows.Media.Animation.DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(0.9))) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
            rt.BeginAnimation(RotateTransform.AngleProperty, anim);
            box.VerticalAlignment = VerticalAlignment.Center;
            return box;
        }

        /// <summary>기다리는 중 한 줄 (고리 + 글)</summary>
        public static FrameworkElement Busy(string text)
        {
            var t = Sub(text, 13);
            t.Margin = new Thickness(10, 0, 0, 0);
            return H(Spinner(20), t);
        }

        /// <summary>바깥 스크롤 (마우스 휠이 안쪽 요소에 막히지 않게)</summary>
        public static ScrollViewer Scroll(UIElement content)
        {
            var sv = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            return sv;
        }

        /// <summary>고르기 알약 묶음 (하나만 고름)</summary>
        public static StackPanel Segments(IList<string> labels, int selected, Action<int> pick)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Count; i++)
            {
                int idx = i;
                var b = new Button { Content = labels[i], Margin = new Thickness(0, 0, 6, 0) };
                Style(b, i == selected ? "Soft" : "Ghost");
                if (i == selected) b.FontWeight = FontWeights.Bold;
                b.Click += (s, e) => Safe(() => pick(idx));
                p.Children.Add(b);
            }
            return p;
        }

        public static Cursor Hand { get { return Cursors.Hand; } }
    }
}
