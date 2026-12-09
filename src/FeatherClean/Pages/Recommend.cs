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
            var junk = (s.Junk ?? new List<JunkItem>()).Where(j => j.Safe && j.DefaultOn && j.HasAnything && !j.Blocked && (Env.IsAdmin || !j.NeedsAdmin)).ToList();
            var starts = (s.Startups ?? new List<StartupItem>()).Where(x => x.Enabled && x.Priority == 2 && (Env.IsAdmin || !x.NeedsAdmin)).ToList();
            var leftovers = (s.Startups ?? new List<StartupItem>()).Where(x => x.Priority == 1 && x.Missing && (Env.IsAdmin || !x.NeedsAdmin) && (x.Kind == StartupKind.Run || x.Kind == StartupKind.Folder)).ToList();
            if (junk.Count == 0 && starts.Count == 0 && leftovers.Count == 0)
            {
                Ask.Info("정리할 게 거의 없어요", "안전한 청소 항목과 끄기 권장 시작프로그램이 없음. 프로그램 삭제는 '프로그램' 화면에서 직접 고르면 됨.", "m-cheer");
                return;
            }

            var d = new Dialog("sparkles", "추천대로 정리할 목록", 560);
            var pickJ = junk.ToDictionary(j => j, j => true);
            var pickS = starts.ToDictionary(x => x, x => true);
            var pickL = leftovers.ToDictionary(x => x, x => true);
            var list = new StackPanel();
            if (junk.Count > 0)
            {
                list.Children.Add(Head("broom", "청소 " + junk.Count + "개 · " + Fmt.Size(junk.Sum(j => j.Size))));
                foreach (var j in junk)
                {
                    var jj = j;
                    list.Children.Add(Line(j.Name, Fmt.Size(j.Size), j.Impact, v => pickJ[jj] = v));
                }
            }
            if (starts.Count > 0)
            {
                list.Children.Add(Head("rocket", "켜질 때 끄기 " + starts.Count + "개 — 언제든 다시 켤 수 있음"));
                foreach (var x in starts)
                {
                    var xx = x;
                    list.Children.Add(Line(x.Name, x.KindLabel, x.Role, v => pickS[xx] = v));
                }
            }
            if (leftovers.Count > 0)
            {
                list.Children.Add(Head("puzzle", "지운 프로그램의 시작 등록 잔재 " + leftovers.Count + "개"));
                foreach (var x in leftovers)
                {
                    var xx = x;
                    list.Children.Add(Line(x.Name, "잔재", "실행 파일이 없음", v => pickL[xx] = v));
                }
            }
            var sv = new ScrollViewer { Content = list, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            d.Body.Children.Add(sv);
            var note = U.Sub("프로그램 삭제·휴지통 비우기·개발 도구 캐시처럼 판단이 필요한 것은 넣지 않음" + (Env.IsAdmin && Settings.RestorePointFirst ? " · 시작 전에 복원 지점을 만듦" : ""), 12.5, true);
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
                if (Env.IsAdmin && Settings.RestorePointFirst) RestorePoint.Create("깃털 정리 — 추천대로 정리 전");
                long freed = 0;
                foreach (var j in doJ)
                {
                    var r = JunkCatalog.Clean(j, CancellationToken.None);
                    freed += r.Freed;
                    History.Add(new HistoryEntry { Kind = "청소", Title = j.Name, Detail = r.Skipped > 0 ? "쓰는 중인 파일 " + r.Skipped + "개는 건너뜀" : "", Freed = r.Freed, ToRecycle = j.ToRecycle });
                }
                int off = 0;
                foreach (var x in doS)
                {
                    var err = StartupScanner.SetEnabled(x, false);
                    if (err == null) { off++; History.Add(new HistoryEntry { Kind = "켜질 때 끄기", Title = x.Name, Detail = x.KindLabel, Undo = UndoKind.StartupOn, UndoData = x.Key }); }
                }
                int del = 0;
                foreach (var x in doL) if (StartupScanner.Delete(x) == null) { del++; History.Add(new HistoryEntry { Kind = "잔재 삭제", Title = x.Name, Detail = "시작 등록 잔재" }); }
                var parts = new List<string>();
                if (freed > 0) parts.Add(Fmt.Size(freed) + " 확보");
                if (off > 0) parts.Add("시작프로그램 " + off + "개 끔");
                if (del > 0) parts.Add("잔재 " + del + "개 삭제");
                return parts.Count == 0 ? "정리할 것이 이미 없었어요" : "추천대로 정리함 — " + string.Join(" · ", parts);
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
            d.Body.Children.Add(U.M(U.Busy("잠시만요 — 창을 닫지 말아 주세요"), 0, 6, 0, 6));
            string result = null;
            d.Loaded += (s, e) =>
            {
                Task.Run(() =>
                {
                    try { result = job(); }
                    catch (Exception ex) { Log.Write(text + " 실패: " + ex); result = "문제가 생겼어요: " + ex.Message; }
                    d.Dispatcher.BeginInvoke(new Action(() => { try { d.Close(true); } catch { } }));
                });
            };
            d.ShowDialog();
            if (done != null) U.Safe(() => done(result));
        }
    }
}
