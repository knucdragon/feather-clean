using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    public abstract class PageBase
    {
        protected readonly MainWindow W;
        protected AppState S { get { return W.S; } }

        protected PageBase(MainWindow w) { W = w; }

        public abstract string Id { get; }
        public abstract string Emoji { get; }
        public abstract string Label { get; }
        public virtual string Badge { get { return null; } }
        public virtual string Tip { get { return null; } }
        public abstract FrameworkElement Build();
        public virtual void OnProgress() { }

        /// <summary>다시 그려도 스크롤 위치를 지킴 (체크할 때마다 맨 위로 튀지 않게)</summary>
        public double ScrollY;
        public void ResetScroll() { ScrollY = 0; }

        /// <summary>머리 + (스크롤되는) 본문 + 아래 고정 단추 줄</summary>
        protected FrameworkElement Frame(UIElement head, UIElement body, UIElement footer = null, bool scroll = true)
        {
            var dock = new DockPanel { LastChildFill = true };
            var top = new Border { Padding = new Thickness(32, 26, 32, 0), Child = head };
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);
            if (footer != null)
            {
                var bar = new Border
                {
                    Background = Theme.B(Theme.Paper),
                    BorderBrush = Theme.B(Theme.Line),
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    Padding = new Thickness(32, 12, 32, 12),
                    Child = footer,
                };
                DockPanel.SetDock(bar, Dock.Bottom);
                dock.Children.Add(bar);
            }
            var inner = new Border { Padding = new Thickness(32, 0, 32, 28), Child = body };
            if (scroll)
            {
                var sv = U.Scroll(inner);
                double want = ScrollY;
                bool restored = want <= 0;
                sv.ScrollChanged += (s, e) =>
                {
                    if (!restored && sv.ScrollableHeight > 0) { restored = true; sv.ScrollToVerticalOffset(want); return; }
                    if (restored) ScrollY = sv.VerticalOffset;
                };
                sv.Loaded += (s, e) => { if (!restored) sv.ScrollToVerticalOffset(want); };
                dock.Children.Add(sv);
            }
            else dock.Children.Add(inner);
            return dock;
        }

        /// <summary>아래 단추 줄: 왼쪽 요약 글 + 오른쪽 단추들</summary>
        protected static FrameworkElement Footer(UIElement left, params UIElement[] right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (left != null) g.Children.Add(left);
            var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            foreach (var r in right)
            {
                if (r == null) continue;
                var fe = r as FrameworkElement;
                if (fe != null) fe.Margin = new Thickness(8, 0, 0, 0);
                p.Children.Add(r);
            }
            Grid.SetColumn(p, 1);
            g.Children.Add(p);
            return g;
        }

        protected static TextBlock GroupHead(string text, string count = null)
        {
            var t = U.T(text + (count != null ? "  " + count : ""), 13, FontWeights.Bold, Theme.B(Theme.Sub));
            t.Margin = new Thickness(4, 18, 0, 6);
            return t;
        }

        /// <summary>검색칸 (안내 글 포함)</summary>
        protected static Grid SearchBox(string text, string hint, Action<string> changed, double width = 240)
        {
            var g = new Grid { Width = width };
            var tb = new TextBox { Text = text ?? "", Padding = new Thickness(34, 7, 10, 7) };
            var ph = U.Sub(hint, 13);
            ph.Margin = new Thickness(36, 0, 0, 0);
            ph.IsHitTestVisible = false;
            ph.Visibility = string.IsNullOrEmpty(text) ? Visibility.Visible : Visibility.Collapsed;
            var ic = Emo.Glyph(Emo.GSearch, 13);
            ic.HorizontalAlignment = HorizontalAlignment.Left;
            ic.Margin = new Thickness(13, 0, 0, 0);
            ic.IsHitTestVisible = false;
            tb.TextChanged += (s, e) => { ph.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; changed(tb.Text); };
            g.Children.Add(tb);
            g.Children.Add(ph);
            g.Children.Add(ic);
            return g;
        }

        protected static Grid Columns(params GridLength[] widths)
        {
            var g = new Grid();
            foreach (var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            return g;
        }

        protected static GridLength Px(double v) { return new GridLength(v); }
        protected static GridLength Star(double v = 1) { return new GridLength(v, GridUnitType.Star); }
        protected static GridLength Auto { get { return GridLength.Auto; } }

        protected static T At<T>(T e, int col) where T : UIElement { Grid.SetColumn(e, col); return e; }
    }
}
