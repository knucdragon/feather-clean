using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>'추천대로 한 번에 정리' — 실행 전에 목록을 보여 주고, 고른 것만 함 (프로그램 삭제는 넣지 않음)</summary>
    public static class Recommend
    {
        public static void Run(MainWindow w)
        {
            var s = w.S;
            var junk = s.RecommendedJunk();
            var starts = s.RecommendedStartups();
            var leftovers = s.RecommendedLeftovers();
            if (junk.Count == 0 && starts.Count == 0 && leftovers.Count == 0)
            {
                Ask.Info("정리할 게 거의 없어요", "안전하게 지울 임시 파일도, 꺼도 되는 시작프로그램도 없어요. 프로그램 삭제는 '설치된 프로그램' 화면에서 직접 골라 주세요.", "m-cheer");
                return;
            }

            var d = new Dialog("sparkles", "추천대로 정리할 목록", 560);
            var pickJ = junk.ToDictionary(j => j, j => true);
            var pickS = starts.ToDictionary(x => x, x => true);
            var pickL = leftovers.ToDictionary(x => x, x => true);
            var list = new StackPanel();
            if (junk.Count > 0)
            {
                list.Children.Add(Head("broom", "임시 파일·캐시 " + junk.Count + "가지 · " + Fmt.Size(junk.Sum(j => j.Size))));
                foreach (var j in junk)
                {
                    var jj = j;
                    list.Children.Add(Line(j.Name, Fmt.Size(j.Size), j.Impact.TrimStart('⚠', ' '), v => pickJ[jj] = v));
                }
            }
            if (starts.Count > 0)
            {
                list.Children.Add(Head("rocket", "시작프로그램 끄기 " + starts.Count + "개 · 언제든 다시 켤 수 있어요"));
                foreach (var x in starts)
                {
                    var xx = x;
                    list.Children.Add(Line(x.Name, x.KindLabel, x.Role, v => pickS[xx] = v));
                }
            }
            if (leftovers.Count > 0)
            {
                list.Children.Add(Head("puzzle", "삭제된 프로그램이 시작프로그램 목록에 남긴 항목 " + leftovers.Count + "개"));
                foreach (var x in leftovers)
                {
                    var xx = x;
                    list.Children.Add(Line(x.Name, "남은 항목", "실행 파일이 없어서 지워도 괜찮아요.", v => pickL[xx] = v));
                }
            }
            var sv = new ScrollViewer { Content = list, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            d.Body.Children.Add(sv);
            var note = U.Sub("프로그램 삭제, 휴지통 비우기, 개발 도구 캐시처럼 직접 판단해야 하는 것은 넣지 않았어요." + (Env.IsAdmin && Settings.RestorePointFirst ? " 시작하기 전에 복원 지점을 만들어요." : ""), 12.5, true);
            note.Margin = new Thickness(0, 12, 0, 0);
            d.Body.Children.Add(note);
            d.AddButton("취소", "Pill", x => x.Close(false));
            d.AddButton("정리하기", "Primary", x => x.Close(true));
            if (d.ShowDialog() != true) return;

            var doJ = pickJ.Where(kv => kv.Value).Select(kv => kv.Key).ToList();
            var doS = pickS.Where(kv => kv.Value).Select(kv => kv.Key).ToList();
            var doL = pickL.Where(kv => kv.Value).Select(kv => kv.Key).ToList();
            Work.Run(w, "추천대로 정리하는 중", () =>
            {
                if (Env.IsAdmin && Settings.RestorePointFirst) RestorePoint.Create("깃털클리너 — 추천대로 정리 전");
                long freed = 0;
                foreach (var j in doJ)
                {
                    var r = JunkCatalog.Clean(j, CancellationToken.None);
                    freed += r.Freed;
                    History.Add(new HistoryEntry { Kind = "청소", Title = j.Name, Detail = r.Skipped > 0 ? "쓰는 중인 파일 " + r.Skipped + "개는 건너뛰었어요" : "", Freed = r.Freed, ToRecycle = j.ToRecycle });
                }
                int off = 0;
                foreach (var x in doS)
                {
                    var err = StartupScanner.SetEnabled(x, false);
                    if (err == null) { off++; History.Add(new HistoryEntry { Kind = "시작프로그램 끄기", Title = x.Name, Detail = x.KindLabel, Undo = UndoKind.StartupOn, UndoData = x.Key }); }
                }
                int del = 0;
                foreach (var x in doL) if (StartupScanner.Delete(x) == null) { del++; History.Add(new HistoryEntry { Kind = "남은 항목 정리", Title = x.Name, Detail = "시작프로그램 목록에 남은 항목", ToRecycle = x.Kind == StartupKind.Folder }); }
                var parts = new List<string>();
                if (freed > 0) parts.Add(Fmt.Size(freed) + " 비움");
                if (off > 0) parts.Add("시작프로그램 " + off + "개 끔");
                if (del > 0) parts.Add("남은 항목 " + del + "개 정리");
                return parts.Count == 0 ? "정리할 것이 이미 없었어요." : "추천대로 정리했어요. " + string.Join(" · ", parts);
            }, note2 =>
            {
                w.S.LastNote = note2;
                w.S.RescanJunk();
                w.S.RescanStartup();
            });
        }

        private static FrameworkElement Head(string emoji, string text)
        {
            var h = U.H(Emo.Img(emoji, 18), U.M(U.T(text, 13, FontWeights.Bold, Theme.B(Theme.Sub)), 8, 0, 0, 0));
            h.Margin = new Thickness(2, 12, 0, 4);
            return h;
        }

        private static FrameworkElement Line(string name, string right, string sub, Action<bool> changed)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var c = U.Check(true, changed);
            c.Margin = new Thickness(0, 0, 10, 0);
            c.VerticalAlignment = VerticalAlignment.Top;
            g.Children.Add(c);
            var v = U.V(U.T(name, 13.5, FontWeights.SemiBold), string.IsNullOrEmpty(sub) ? null : U.Sub(sub, 12, true));
            Grid.SetColumn(v, 1);
            g.Children.Add(v);
            var r = U.Sub(right, 12.5);
            r.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(r, 2);
            g.Children.Add(r);
            return g;
        }
    }

    /// <summary>뒤에서 일하고 끝나면 결과 — 그동안 작은 창에 고리를 보여 줌</summary>
    public static class Work
    {
        public static void Run(MainWindow w, string text, Func<string> job, Action<string> done)
        {
            var d = new Dialog("hourglass", text, 360);
            d.Body.Children.Add(U.M(U.Busy("잠시만 기다려 주세요. 끝나면 이 창은 저절로 닫혀요."), 0, 6, 0, 6));
            string result = null;
            bool finished = false;
            d.Closing += (s, e) => { if (!finished) e.Cancel = true; }; // 일하는 중에는 닫히지 않게
            d.Loaded += (s, e) =>
            {
                Task.Run(() =>
                {
                    try { result = job(); }
                    catch (Exception ex) { Log.Write(text + " 실패: " + ex); result = "문제가 생겼어요: " + ex.Message; }
                    d.Dispatcher.BeginInvoke(new Action(() => { finished = true; try { d.Close(true); } catch { } }));
                });
            };
            d.ShowDialog();
            if (done != null) U.Safe(() => done(result));
        }
    }
}
