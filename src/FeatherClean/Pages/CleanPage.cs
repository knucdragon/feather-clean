using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>청소 — 항목별 크기·지우면 생기는 일을 보고 고름. 캐시는 바로 지우고 개인 파일 쪽은 휴지통으로</summary>
    public sealed class CleanPage : PageBase
    {
        public override void Refresh() { S.RescanJunk(); }
        private readonly HashSet<string> _open = new HashSet<string>();
        private static readonly string[] Groups = { "윈도우", "브라우저", "앱과 그래픽", "개발 도구", "남은 설치 파일", "다운로드" };

        public CleanPage(MainWindow w) : base(w) { }
        public override string Id { get { return "clean"; } }
        public override string Emoji { get { return "broom"; } }
        public override string Label { get { return "청소"; } }
        public override string Badge { get { if (S.Junk == null) return null; long n = S.RecommendedJunk().Sum(j => j.Size); return n < 100L * 1024 * 1024 ? null : Fmt.Size(n); } }

        public override FrameworkElement Build()
        {
            var head = U.PageHead("broom", "청소", "임시 파일과 캐시는 바로 지우고, 설치하고 남은 파일과 다운로드 파일은 휴지통으로 보내요. 로그인, 쿠키, 방문 기록은 건드리지 않아요(쿠키는 '브라우저 정리'에서 골라 지워요).",
                U.GlyphBtn(Emo.GRefresh, () => S.RescanJunk(), "다시 검사 (F5)"));
            if (S.Junk == null || S.ScanningJunk)
                return Frame(head, U.Empty("m-search", "어디에 쌓였는지 재는 중이에요", "윈도우, 브라우저, 앱이 쌓아 둔 파일과 설치하고 남은 파일을 확인해요."));

            var body = new StackPanel();
            if (!Env.IsAdmin && S.Junk.Any(j => j.Blocked))
                body.Children.Add(U.Banner("key", "윈도우 업데이트 파일처럼 관리자 권한이 있어야 정리할 수 있는 항목이 " + S.Junk.Count(j => j.Blocked) + "개 있어요.", Theme.Sub, Theme.Hover,
                    U.Btn("관리자 권한으로 열기", () => W.NeedAdmin("윈도우 시스템 파일 정리"), "Soft")));

            body.Children.Add(ScheduleCard());

            var clean = new List<JunkItem>();
            foreach (var g in Groups)
            {
                var items = S.Junk.Where(j => j.Group == g && (j.HasAnything || j.Blocked)).ToList();
                clean.AddRange(S.Junk.Where(j => j.Group == g && !j.HasAnything && !j.Blocked));
                if (items.Count == 0) continue;
                body.Children.Add(GroupHead(g, Fmt.Size(items.Sum(i => i.Size))));
                var card = new StackPanel();
                foreach (var j in items.OrderByDescending(x => x.Size)) card.Children.Add(Item(j));
                body.Children.Add(U.Card(card, 6));
            }
            if (clean.Count > 0)
            {
                var t = U.Sub("이미 깨끗한 곳 " + clean.Count + "군데: " + string.Join(", ", clean.Select(c => c.Name)), 12, true);
                t.Margin = new Thickness(4, 16, 0, 0);
                body.Children.Add(t);
            }

            var picked = S.Junk.Where(j => j.Checked && !j.Blocked).ToList();
            long total = picked.Sum(Size);
            var left = U.V(U.T(picked.Count + "가지 골랐어요 · " + Fmt.Size(total), 15, FontWeights.Bold), U.Sub("쓰는 중인 파일은 건너뛰고, 정리한 내용은 '기록'에 남아요.", 12));
            var go = U.Btn("청소하기", Clean, "Primary", "broom");
            go.IsEnabled = picked.Count > 0;
            return Frame(head, body, Footer(left, go));
        }

        // ───────────── 예약 정리 ─────────────
        private AutoCleanState _auto;

        private FrameworkElement ScheduleCard()
        {
            if (_auto == null) _auto = S.Demo ? new AutoCleanState { On = true, Next = DateTime.Today.AddDays(12).AddHours(12.5) } : AutoClean.Read();
            var a = _auto;
            var g = Columns(Auto, Star(), Auto);
            var im = Emo.Img("clock", 28);
            im.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(im);
            var when = a.Weekly ? "매주 월요일 낮 12시 30분" : "매달 1일 낮 12시 30분";
            var title = U.H(U.T("예약 정리", 14, FontWeights.Bold), U.M(a.On ? U.Chip(when, Theme.Ok, Theme.OkSoft, null, 11) : U.Chip("꺼짐", Theme.Sub, Theme.Hover, null, 11), 8, 0, 0, 0));
            var lines = new List<string>();
            if (a.On && a.Next != DateTime.MinValue) lines.Add("다음 정리 " + Fmt.Date(a.Next) + " " + a.Next.ToString("HH:mm"));
            var last = S.Demo ? null : AutoClean.LastText();
            if (last != null) lines.Add("지난 정리 " + last);
            if (a.Error != null) lines.Add("작업 스케줄러를 읽지 못했어요: " + a.Error);
            var desc = a.On ? string.Join(" · ", lines) + (lines.Count > 0 ? ". " : "") + "임시 파일·브라우저 캐시만 비우고, 그때만 잠깐 켜졌다 꺼져요."
                            : "켜 두면 임시 파일·브라우저 캐시처럼 지워도 되는 것만 정해 둔 때 자동으로 비워요. 백그라운드에 상주하지 않아요.";
            var v = U.V(title, U.M(U.Sub(desc, 12.5, true), 0, 3, 0, 0));
            if (a.On)
            {
                var opts = U.H(U.Segments(new[] { "매달", "매주" }, a.Weekly ? 1 : 0, i => SetSchedule(true, i == 1)),
                    U.M(U.Switch("정리한 뒤 알림 보기", AutoClean.Notify, x => AutoClean.Notify = x), 14, 0, 0, 0));
                opts.Margin = new Thickness(0, 6, 0, 0);
                v.Children.Add(opts);
            }
            g.Children.Add(At(v, 1));
            var sw = U.Switch(a.On ? "켜짐" : "꺼짐", a.On, x => SetSchedule(x, a.Weekly));
            sw.VerticalAlignment = VerticalAlignment.Center;
            sw.Margin = new Thickness(14, 0, 0, 0);
            g.Children.Add(At(sw, 2));
            var card = U.Card(g, 14);
            card.Margin = new Thickness(0, 0, 0, 4);
            return card;
        }

        private void SetSchedule(bool on, bool weekly)
        {
            string err = null;
            if (S.Demo) { _auto.On = on; _auto.Weekly = weekly; W.Render(); return; }
            if (on) err = AutoClean.Enable(weekly);
            else { Settings.Set("autoCleanFreq", weekly ? "week" : "month"); if (_auto != null && _auto.On) err = AutoClean.Disable(); }
            if (err != null) Ask.Info(on ? "예약 정리를 켜지 못했어요" : "예약 정리를 끄지 못했어요", err, "warn");
            _auto = null;
            W.Render();
        }

        private static long Size(JunkItem j)
        {
            if (j.Mode == JunkMode.OldInstallers && j.FileList != null) return j.FileList.Where(f => f.Checked).Sum(f => f.Size);
            return j.Size;
        }

        private FrameworkElement Item(JunkItem j)
        {
            var g = Columns(Px(34), Px(40), Star(), Auto, Px(36));
            var c = U.Check(j.Checked && !j.Blocked, v => { j.Checked = v; W.Render(); });
            c.IsEnabled = !j.Blocked;
            g.Children.Add(c);
            g.Children.Add(At(Emo.Img(j.Emoji, 26), 1));
            var title = U.H(U.T(j.Name, 14, FontWeights.SemiBold), j.NeedsAdmin ? U.M(U.AdminChip(), 8, 0, 0, 0) : null, j.ToRecycle ? U.M(U.Chip("휴지통으로", Theme.Sub, Theme.Hover, "recycle", 11), 8, 0, 0, 0) : null);
            var text = U.V(title, j.Blocked ? U.Explain(j.Desc, "관리자 권한으로 열면 크기를 재고 정리할 수 있어요.") : U.Explain(j.Desc, j.Impact));
            g.Children.Add(At(text, 2));
            var size = U.T(j.Blocked ? "—" : Fmt.Size(Size(j)), 14, FontWeights.Bold, Theme.B(j.Size > 1024L * 1024 * 1024 ? Theme.AccentDeep : Theme.Ink));
            size.Margin = new Thickness(12, 0, 6, 0);
            g.Children.Add(At(size, 3));
            bool open = _open.Contains(j.Id);
            var more = U.GlyphBtn(open ? Emo.GChevronDown : Emo.GChevronRight, () => { if (!_open.Remove(j.Id)) _open.Add(j.Id); W.Render(); }, "어떤 파일인지 보기", 30);
            g.Children.Add(At(more, 4));
            var box = new StackPanel();
            box.Children.Add(g);
            if (open) box.Children.Add(Detail(j));
            return U.Row(box, null, 12, j.Blocked ? (Action)null : () => { j.Checked = !j.Checked; W.Render(); });
        }

        private FrameworkElement Detail(JunkItem j)
        {
            var p = new StackPanel { Margin = new Thickness(74, 8, 40, 4) };
            if (j.Mode == JunkMode.OldInstallers && j.FileList != null)
            {
                if (j.FileList.Count == 0) p.Children.Add(U.Sub("30일 넘은 설치 파일이 없어요.", 12.5));
                foreach (var f in j.FileList.Take(200))
                {
                    var ff = f;
                    var row = Columns(Px(30), Star(), Auto, Auto);
                    row.Margin = new Thickness(0, 3, 0, 3);
                    row.Children.Add(U.Check(f.Checked, x => { ff.Checked = x; W.Render(); }));
                    row.Children.Add(At(U.T(Path.GetFileName(f.Path), 12.5), 1));
                    row.Children.Add(At(U.M(U.Sub(Fmt.Ago(f.Modified), 12), 12, 0, 0, 0), 2));
                    row.Children.Add(At(U.M(U.T(Fmt.Size(f.Size), 12.5, FontWeights.SemiBold), 12, 0, 0, 0), 3));
                    p.Children.Add(row);
                }
                return p;
            }
            var paths = j.FoundPaths.Count > 0 ? j.FoundPaths : j.Paths.ToList();
            foreach (var path in paths.Take(12))
            {
                var pp = path;
                var row = Columns(Star(), Auto);
                row.Margin = new Thickness(0, 2, 0, 2);
                row.Children.Add(U.Sub(path, 12));
                var b = U.Btn("열기", () => Shell.ShowInExplorer(pp), "Ghost");
                b.FontSize = 11.5;
                row.Children.Add(At(b, 1));
                p.Children.Add(row);
            }
            if (j.Count > 0) p.Children.Add(U.M(U.Sub("파일 " + Fmt.Count(j.Count) + "개가 들어 있어요.", 12), 0, 4, 0, 0));
            return p;
        }

        private void Clean()
        {
            var picked = S.Junk.Where(j => j.Checked && !j.Blocked).ToList();
            if (picked.Count == 0) return;
            if (picked.Any(j => j.NeedsAdmin) && !Env.IsAdmin)
            {
                picked = picked.Where(j => !j.NeedsAdmin).ToList();
                if (picked.Count == 0) { W.NeedAdmin("윈도우 시스템 파일 정리"); return; }
            }
            var items = picked.Select(j => j.Name + " — " + Fmt.Size(Size(j)) + (j.ToRecycle ? " (휴지통으로)" : "")).ToList();
            bool recycleBin = picked.Any(j => j.Mode == JunkMode.RecycleBin);
            if (!Ask.Confirm("broom", "고른 항목을 정리할까요?", "모두 " + Fmt.Size(picked.Sum(Size)) + "예요. 쓰는 중인 파일은 건너뛰어요.", items, "청소하기", recycleBin,
                recycleBin ? "휴지통을 비우면 그 안의 파일은 되살릴 수 없어요." : "캐시와 임시 파일은 바로 지우고, '휴지통으로' 표시가 있는 항목은 휴지통에서 되살릴 수 있어요.")) return;
            Work.Run(W, "청소하는 중", () =>
            {
                long freed = 0; int skipped = 0;
                foreach (var j in picked)
                {
                    var r = JunkCatalog.Clean(j, CancellationToken.None);
                    freed += r.Freed; skipped += r.Skipped;
                    History.Add(new HistoryEntry { Kind = "청소", Title = j.Name, Detail = r.Skipped > 0 ? "쓰는 중인 파일 " + r.Skipped + "개는 건너뛰었어요" : "", Freed = r.Freed, ToRecycle = j.ToRecycle });
                }
                return Fmt.Size(freed) + "를 비웠어요." + (skipped > 0 ? " 쓰는 중인 파일 " + Fmt.Count(skipped) + "개는 건너뛰었어요. 브라우저를 닫고 다시 하면 더 지워져요." : "");
            }, note =>
            {
                S.LastNote = "청소를 마쳤어요. " + note;
                S.RescanJunk();
                Ask.Info("청소했어요", note, "m-cheer");
            });
        }
    }
}
