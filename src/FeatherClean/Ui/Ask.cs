using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FeatherClean.Core;

namespace FeatherClean.Ui
{
    /// <summary>우리 모양의 대화 창 (둥근 카드, 제목 페이퍼로지)</summary>
    public class Dialog : Window
    {
        public readonly StackPanel Body = new StackPanel();
        protected readonly StackPanel Buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        public static Window OwnerWindow;

        public Dialog(string emoji, string title, double width = 460)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = width + 40;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            FontFamily = Theme.Body;
            Title = title;
            if (OwnerWindow != null && OwnerWindow.IsVisible) Owner = OwnerWindow;
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var head = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var im = Emo.Img(emoji, 28);
            im.Margin = new Thickness(0, 0, 10, 0);
            head.Children.Add(im);
            var t = U.TitleText(title, 19);
            t.TextWrapping = TextWrapping.Wrap;
            _titleText = t;
            Grid.SetColumn(t, 1);
            head.Children.Add(t);
            var close = U.GlyphBtn(Emo.GClose, () => { DialogResult = false; }, "닫기", 30);
            Grid.SetColumn(close, 2);
            head.Children.Add(close);

            var inner = new StackPanel();
            inner.Children.Add(head);
            inner.Children.Add(Body);
            inner.Children.Add(Buttons);
            var card = new Border
            {
                Background = Theme.B(Theme.Paper),
                BorderBrush = Theme.B(Theme.LineStrong),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(24, 20, 24, 22),
                Margin = new Thickness(20),
                Child = inner,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Direction = 270, Opacity = Theme.Dark ? 0.5 : 0.16, Color = Colors.Black },
            };
            Content = card;
            card.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { DialogResult = false; } };
        }

        private readonly TextBlock _titleText;

        /// <summary>창 위쪽 제목 바꾸기 (진행 → 끝남)</summary>
        public void SetTitle(string title) { Title = title; if (_titleText != null) _titleText.Text = title; }

        public Button AddButton(string text, string style, Action<Dialog> click)
        {
            var b = U.Btn(text, () => click(this), style);
            b.Margin = new Thickness(8, 0, 0, 0);
            Buttons.Children.Add(b);
            return b;
        }

        public void Close(bool ok) { DialogResult = ok; }
    }

    public static class Ask
    {
        public static void Info(string title, string message, string emoji = "info")
        {
            if (Application.Current == null) return;
            var d = new Dialog(emoji, title);
            d.Body.Children.Add(U.T(message, 13.5, null, null, true));
            d.AddButton("확인", "Primary", x => x.Close(true));
            d.ShowDialog();
        }

        /// <summary>확인 창 — 무엇을 하는지·되돌릴 수 있는지 보여 주고 물음</summary>
        public static bool Confirm(string emoji, string title, string message, IList<string> items, string okText, bool danger = false, string note = null)
        {
            return MakeConfirm(emoji, title, message, items, okText, danger, note).ShowDialog() == true;
        }

        public static Dialog MakeConfirm(string emoji, string title, string message, IList<string> items, string okText, bool danger = false, string note = null)
        {
            var d = new Dialog(emoji, title, 480);
            if (!string.IsNullOrEmpty(message)) d.Body.Children.Add(U.T(message, 13.5, null, null, true));
            if (items != null && items.Count > 0)
            {
                var list = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                int shown = 0;
                foreach (var it in items)
                {
                    if (shown++ >= 12) { list.Children.Add(U.Sub("… 외 " + (items.Count - 12) + "개", 12.5)); break; }
                    var row = U.T("· " + it, 13, null, Theme.B(Theme.Sub));
                    row.Margin = new Thickness(0, 2, 0, 2);
                    row.TextTrimming = TextTrimming.CharacterEllipsis;
                    row.ToolTip = it;
                    list.Children.Add(row);
                }
                d.Body.Children.Add(new Border { Background = Theme.B(Theme.Back), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 8, 14, 10), Margin = new Thickness(0, 8, 0, 0), Child = list });
            }
            if (!string.IsNullOrEmpty(note))
            {
                var n = U.Sub(note, 12.5, true);
                n.Margin = new Thickness(0, 12, 0, 0);
                d.Body.Children.Add(n);
            }
            d.AddButton("취소", "Pill", x => x.Close(false));
            d.AddButton(okText, danger ? "Danger" : "Primary", x => x.Close(true));
            return d;
        }
    }

}
