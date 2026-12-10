using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>기록·되돌리기 — 무엇을 했는지 남기고, 끈 것은 다시 켬. 복원 지점·설정도 여기서</summary>
    public sealed class HistoryPage : PageBase
    {
        private bool _all;

        public HistoryPage(MainWindow w) : base(w) { }
        public override string Id { get { return "history"; } }
        public override string Emoji { get { return "scroll"; } }
        public override string Label { get { return "기록·설정"; } }

        public override FrameworkElement Build()
        {
            var head = U.PageHead("scroll", "기록·설정", "정리한 내용을 모두 남겨요. 끈 시작프로그램은 여기서 다시 켤 수 있고, 지운 파일은 휴지통에서 되살릴 수 있어요.");
            var body = new StackPanel();
            var items = History.Items.OrderByDescending(x => x.Time).ToList();

            // 요약
            var sum = Columns(Star(), Star(), Star());
            sum.Children.Add(Stat("broom", "지금까지 비운 공간", Fmt.Size(History.TotalFreed)));
            sum.Children.Add(At(Stat("rocket", "꺼 둔 시작프로그램", items.Count(x => IsStartupUndo(x.Undo) && !x.Undone) + "개"), 1));
            sum.Children.Add(At(Stat("trash", "지운 프로그램", items.Count(x => x.Kind == "프로그램 삭제") + "개"), 2));
            sum.Margin = new Thickness(-6, 0, -6, 0);
            body.Children.Add(sum);

            body.Children.Add(GroupHead("기록", items.Count > 0 ? items.Count + "건" : null));
            var list = new StackPanel();
            if (items.Count == 0) list.Children.Add(U.Empty("m-sleepy", "아직 정리한 기록이 없어요", "청소하거나 프로그램을 지우거나 시작프로그램을 끄면 여기에 남아요."));
            string lastDay = null;
            foreach (var e in items.Take(_all ? 2000 : 80))
            {
                var day = e.Time.Date == DateTime.Today ? "오늘" : e.Time.Date == DateTime.Today.AddDays(-1) ? "어제" : e.Time.ToString("yyyy.MM.dd");
                if (day != lastDay)
                {
                    lastDay = day;
                    var h = U.T(day, 12.5, FontWeights.Bold, Theme.B(Theme.Sub));
                    h.Margin = new Thickness(12, list.Children.Count == 0 ? 6 : 14, 0, 2);
                    list.Children.Add(h);
                }
                list.Children.Add(Row(e));
            }
            if (!_all && items.Count > 80)
            {
                var more = U.Btn("이전 기록 " + (items.Count - 80) + "건 더 보기", () => { _all = true; W.Render(); }, "Ghost");
                more.HorizontalAlignment = HorizontalAlignment.Center;
                list.Children.Add(more);
            }
            body.Children.Add(U.Card(list, 6));

            // 복원 지점
            body.Children.Add(GroupHead("복원 지점"));
            var rp = Columns(Auto, Star(), Auto, Auto);
            var im = Emo.Img("shield", 30);
            im.Margin = new Thickness(0, 0, 14, 0);
            rp.Children.Add(im);
            rp.Children.Add(At(U.V(U.T("윈도우 복원 지점", 14, FontWeights.Bold),
                U.M(U.Sub("큰 정리 전에 PC 상태를 저장해 두면 문제가 생겼을 때 그 시점으로 되돌릴 수 있어요. 관리자 권한이 필요하고, 윈도우는 하루에 하나만 만들어요.", 12.5, true), 0, 3, 0, 0)), 1));
            var mk = U.Btn("지금 만들기", MakeRestorePoint, "Soft");
            mk.Margin = new Thickness(12, 0, 0, 0);
            rp.Children.Add(At(mk, 2));
            var open = U.Btn("복원 창 열기", () => Shell.Open("rstrui.exe"), "Ghost");
            open.Margin = new Thickness(6, 0, 0, 0);
            rp.Children.Add(At(open, 3));
            body.Children.Add(U.Card(rp, 18));

            // 설정
            body.Children.Add(GroupHead("설정"));
            var st = new StackPanel();
            st.Children.Add(Setting("조용히 삭제", "MSI·Inno로 설치한 프로그램은 제거 창 없이 지워요. 나머지는 원래 제거 창이 떠요.", Settings.QuietUninstall, v => Settings.QuietUninstall = v));
            st.Children.Add(Setting("정리 전에 복원 지점 만들기", "'추천대로 정리'와 프로그램 삭제 전에 복원 지점을 만들어요(관리자 권한으로 열었을 때).", Settings.RestorePointFirst, v => Settings.RestorePointFirst = v));
            st.Children.Add(Setting("시작프로그램을 프로그램별로 묶어 보기", "같은 프로그램이 등록한 시작프로그램, 예약 작업, 서비스를 한데 모아 보여 드려요.", Settings.GroupStartup, v => Settings.GroupStartup = v));
            st.Children.Add(Setting("샌드박스에 공동인증서 가져가기", "샌드박스 안에서 PC의 공동인증서(NPKI 폴더)를 읽기 전용으로 써요.", Settings.SandboxCerts, v => Settings.SandboxCerts = v));
            var links = U.H(U.Btn("기록 폴더 열기", () => Shell.Open(AppPaths.DataDir), "Ghost", "openfolder"),
                U.Btn("휴지통 열기", () => Shell.Open("shell:RecycleBinFolder"), "Ghost", "recycle"),
                U.Btn("중복 파일 비교 기록 지우기", () => { DupFinder.ClearCache(); Ask.Info("지웠어요", "다음 중복 검사는 모든 파일을 처음부터 다시 읽어요.", "check"); }, "Ghost", "repeat"));
            links.Margin = new Thickness(4, 10, 0, 0);
            st.Children.Add(links);
            body.Children.Add(U.Card(st, 14));

            var about = U.Sub("깃털클리너 v" + MainWindow.Version + " · 모든 기능 무료, 광고 없음 · 쓸 때만 켜지고 백그라운드에 상주하지 않아요. 예약 정리도 정해진 때 한 번 실행하고 바로 끝나요.", 12, true);
            about.Margin = new Thickness(4, 16, 0, 0);
            body.Children.Add(about);
            return Frame(head, body);
        }

        private FrameworkElement Stat(string emoji, string title, string value)
        {
            var v = new StackPanel();
            v.Children.Add(U.H(Emo.Img(emoji, 22), U.M(U.T(title, 13, FontWeights.Bold, Theme.B(Theme.Sub)), 8, 0, 0, 0)));
            v.Children.Add(U.M(U.TitleText(value, 24), 0, 10, 0, 0));
            var c = U.Card(v, 18);
            c.Margin = new Thickness(6);
            return c;
        }

        private static FrameworkElement Setting(string title, string desc, bool on, Action<bool> changed)
        {
            var g = Columns(Star(), Auto);
            g.Children.Add(U.V(U.T(title, 13.5, FontWeights.SemiBold), U.M(U.Sub(desc, 12, true), 0, 2, 0, 0)));
            var sw = U.Switch(null, on, changed);
            sw.VerticalAlignment = VerticalAlignment.Center;
            sw.Margin = new Thickness(16, 0, 0, 0);
            g.Children.Add(At(sw, 1));
            return U.Row(g, null, 8);
        }

        private static string KindEmoji(string kind)
        {
            switch (kind)
            {
                case "청소": return "broom";
                case "프로그램 삭제": return "trash";
                case "남은 폴더": return "folder";
                case "켜질 때 끄기":
                case "시작프로그램 끄기": return "zzz";
                case "켜질 때 켜기":
                case "시작프로그램 켜기": return "rocket";
                case "잔재 삭제":
                case "남은 항목 정리": return "puzzle";
                case "지금 끄기":
                case "지금 종료": return "stop";
                case "중복 파일": return "pages";
                case "큰 파일": return "package";
                case "복원 지점": return "shield";
                case "쿠키 정리": return "globe";
                case "메뉴 항목 끄기":
                case "메뉴 항목 켜기": return "point";
                case "프로그램 업데이트": return "repeat";
                case "예약 정리": return "clock";
                case "보안 흔적 정리": return "bank";
                case "키보드 설정 고침": return "keyboard";
                case "인터넷 설정 초기화": return "globe";
                default: return "check";
            }
        }

        private FrameworkElement Row(HistoryEntry e)
        {
            var g = Columns(Px(40), Star(), Auto, Auto);
            g.Children.Add(Emo.Img(KindEmoji(e.Kind), 24));
            var title = U.H(U.M(U.Chip(e.Kind, Theme.Sub, Theme.Hover, null, 11), 0, 0, 8, 0), U.T(e.Title, 13.5, FontWeights.SemiBold, Theme.B(e.Undone ? Theme.Sub : Theme.Ink)),
                e.Undone ? U.M(U.Chip("되돌림", Theme.Ok, Theme.OkSoft, null, 11), 8, 0, 0, 0) : null);
            var meta = string.Join(" · ", new[] { e.Time.ToString("HH:mm"), e.Detail, e.ToRecycle ? "휴지통에서 되살릴 수 있어요" : null }.Where(x => !string.IsNullOrEmpty(x)));
            g.Children.Add(At(U.V(title, U.M(U.Sub(meta, 12, true), 0, 3, 0, 0)), 1));
            if (e.Freed > 0)
            {
                var f = U.T(Fmt.Size(e.Freed), 13, FontWeights.Bold, Theme.B(Theme.AccentDeep));
                f.Margin = new Thickness(12, 0, 0, 0);
                g.Children.Add(At(f, 2));
            }
            if (e.Undo != UndoKind.None && !e.Undone)
            {
                var b = U.Btn(e.Undo == UndoKind.CookieRestore ? "되돌리기" : "다시 켜기", () => Undo(e), "Pill");
                b.FontSize = 12;
                b.Padding = new Thickness(12, 5, 12, 5);
                b.Margin = new Thickness(12, 0, 0, 0);
                g.Children.Add(At(b, 3));
            }
            return U.Row(g, null, 10);
        }

        private static bool IsStartupUndo(UndoKind k) { return k == UndoKind.StartupOn || k == UndoKind.TaskOn || k == UndoKind.ServiceStart || k == UndoKind.StoreTaskOn; }

        private void Undo(HistoryEntry e)
        {
            if (e.Undo == UndoKind.MenuOn) { UndoMenu(e); return; }
            if (e.Undo == UndoKind.CookieRestore) { UndoCookies(e); return; }
            var it = S.Startups == null ? null : S.Startups.FirstOrDefault(x => x.Key == e.UndoData);
            if (it == null)
            {
                Ask.Info("항목을 찾지 못했어요", "이미 지워졌거나 프로그램이 삭제된 것 같아요. '시작프로그램' 화면에서 확인해 주세요.", "warn");
                return;
            }
            if (it.NeedsAdmin && !Env.IsAdmin) { W.NeedAdmin("모든 사용자용 시작 항목 다시 켜기"); return; }
            if (!it.Enabled)
            {
                var err = StartupScanner.SetEnabled(it, true);
                if (err != null) { Ask.Info("다시 켜지 못했어요", err, "warn"); return; }
            }
            History.MarkUndone(e);
            S.LastNote = "'" + it.Name + "' 항목을 다시 켰어요. 다음 부팅 때부터 자동으로 실행돼요.";
            S.Notify();
        }

        private void UndoMenu(HistoryEntry e)
        {
            var m = S.Menus == null ? null : S.Menus.FirstOrDefault(x => x.Key == e.UndoData);
            if (m == null) { Ask.Info("항목을 찾지 못했어요", "프로그램이 지워졌거나 메뉴 항목이 바뀐 것 같아요. '오른쪽 클릭 메뉴' 화면에서 확인해 주세요.", "warn"); return; }
            var err = m.Enabled ? null : ContextMenus.SetEnabled(m, true);
            if (err != null) { Ask.Info("다시 켜지 못했어요", err, "warn"); return; }
            History.MarkUndone(e);
            S.LastNote = "오른쪽 클릭 메뉴에 '" + m.Name + "' 항목을 다시 켰어요.";
            S.Notify();
        }

        private void UndoCookies(HistoryEntry e)
        {
            if (!Ask.Confirm("return", "쿠키를 지우기 전으로 되돌릴까요?", "백업해 둔 쿠키 파일로 바꿔요. 그 뒤에 새로 생긴 쿠키(새로 한 로그인 등)는 사라져요.", null, "되돌리기", false,
                "브라우저를 닫은 뒤에 눌러 주세요.")) return;
            var err = CookieCleaner.Restore(e.UndoData);
            if (err != null) { Ask.Info("되돌리지 못했어요", err, "warn"); return; }
            History.MarkUndone(e);
            S.LastNote = "쿠키를 지우기 전으로 되돌렸어요.";
            S.Cookies = null;
            S.Notify();
        }

        private void MakeRestorePoint()
        {
            if (!Env.IsAdmin) { W.NeedAdmin("복원 지점 만들기"); return; }
            string err = null;
            Work.Run(W, "복원 지점을 만드는 중", () => { err = RestorePoint.Create("깃털클리너 — 직접 만든 복원 지점"); return err; }, r =>
            {
                if (r == null)
                {
                    History.Add(new HistoryEntry { Kind = "복원 지점", Title = "복원 지점 만듦", Detail = "깃털클리너 — 직접 만든 복원 지점" });
                    Ask.Info("복원 지점을 만들었어요", "문제가 생기면 '복원 창 열기'에서 이 시점으로 되돌릴 수 있어요.", "m-cheer");
                }
                else Ask.Info("복원 지점을 만들지 못했어요", r, "warn");
                W.Render();
            });
        }
    }
}
