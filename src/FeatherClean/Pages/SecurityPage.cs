using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using FeatherClean.Core;
using FeatherClean.Ui;

namespace FeatherClean.Pages
{
    /// <summary>
    /// 은행·공공 보안 프로그램 한 번에 지우기 (구라제거기와 같은 일)
    /// — 설치 목록에서 보안 프로그램만 모아 모두 고른 채로 보여 주고, 업무용은 '남기기'로 빼 둠
    /// — 지운 뒤 남는 루트 인증서·제조사 폴더·자동 실행 항목까지 정리, 키보드·인터넷 문제 고치기
    /// </summary>
    public sealed class SecurityPage : PageBase
    {
        private readonly HashSet<string> _off = new HashSet<string>();      // 고르기에서 뺀 프로그램
        private readonly HashSet<string> _traceOff = new HashSet<string>(); // 고르기에서 뺀 흔적
        private TextBlock _sumText;
        private Button _goBtn;

        public SecurityPage(MainWindow w) : base(w) { }
        public override string Id { get { return "security"; } }
        public override string Emoji { get { return "bank"; } }
        public override string Label { get { return "은행 보안 프로그램"; } }

        public override string Badge
        {
            get
            {
                if (S.Apps == null) return null;
                int n = S.SecurityToRemove().Count + S.SecurityTraceCount;
                return n > 0 ? n.ToString() : null;
            }
        }

        public override void Refresh() { S.RescanApps(); }

        private List<InstalledApp> Apps()
        {
            return (S.Apps ?? new List<InstalledApp>()).Where(a => a.IsSecurityModule)
                .OrderBy(a => SecurityKeep.Has(a.Name) ? 1 : 0).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private List<SecurityTrace> Traces() { return S.Traces ?? new List<SecurityTrace>(); }

        private bool Picked(InstalledApp a) { return !_off.Contains(a.Id) && !SecurityKeep.Has(a.Name); }
        private bool Picked(SecurityTrace t) { return !_traceOff.Contains(t.Key); }

        public override FrameworkElement Build()
        {
            var tools = HeadTools(U.Btn("샌드박스에서 열기", () => SandboxDialog.Open(W), "Pill", "bank", "보안 프로그램을 PC에 설치하지 않고 은행·공공 사이트를 써요"),
                U.GlyphBtn(Emo.GRefresh, () => S.RescanApps(), "다시 검사 (F5)"));
            var head = U.PageHead("bank", "은행·공공 보안 프로그램",
                "인터넷뱅킹·홈택스·정부24에 들어갈 때 설치된 보안 프로그램을 한 번에 지워요. 지워도 그 사이트에 다시 들어가면 필요한 것만 다시 설치하라고 알려 줘요.", tools);
            if (S.Apps == null || S.ScanningApps)
                return Frame(head, U.Empty("m-search", "보안 프로그램을 찾는 중이에요", "설치 목록, 자동 실행 항목, 인증서 저장소를 함께 확인해요."));

            var apps = Apps();
            var traces = Traces();
            var body = new StackPanel();
            if (apps.Count == 0 && traces.Count == 0)
            {
                body.Children.Add(U.Card(U.Empty("m-cheer", "은행·공공 보안 프로그램이 없어요",
                    "깨끗해요. 다음에 은행이나 홈택스를 쓸 때 샌드박스에서 열면 보안 프로그램이 PC에 남지 않아요.",
                    U.Btn("샌드박스에서 열기", () => SandboxDialog.Open(W), "Soft", "bank")), 10));
                body.Children.Add(FixCard());
                return Frame(head, body);
            }

            if (apps.Count > 0)
            {
                body.Children.Add(GroupHead("설치된 보안 프로그램", apps.Count + "개"));
                var list = new StackPanel();
                foreach (var a in apps) list.Children.Add(AppRow(a));
                body.Children.Add(U.Card(list, 6));
            }

            if (traces.Count > 0)
            {
                body.Children.Add(GroupHead("프로그램 없이 남은 흔적", traces.Count + "개"));
                var list = new StackPanel();
                var intro = U.Sub("보안 프로그램이 PC에 넣어 둔 인증서·폴더·자동 실행 항목이에요. 프로그램이 이미 없으니 지워도 괜찮아요. 특히 인증서는 남겨 두면 보안에 좋지 않아요.", 12.5, true);
                intro.Margin = new Thickness(14, 8, 14, 6);
                list.Children.Add(intro);
                foreach (var t in traces.OrderBy(x => (int)x.Kind)) list.Children.Add(TraceRow(t));
                body.Children.Add(U.Card(list, 6));
            }

            body.Children.Add(FixCard());

            _sumText = U.T("", 15, FontWeights.Bold);
            var left = U.V(_sumText, U.Sub("업무에 쓰는 것은 '남기기'를 누르면 다음부터 빼고 보여 드려요.", 12));
            _goBtn = U.Btn("모두 지우기", RemoveAll, "Danger", "trash");
            UpdateSum();
            return Frame(head, body, Footer(left, _goBtn));
        }

        // ───────────── 줄 ─────────────
        private FrameworkElement AppRow(InstalledApp a)
        {
            bool keep = SecurityKeep.Has(a.Name);
            var g = Columns(Px(34), Px(44), Star(), Px(86), Auto);
            var c = U.Check(Picked(a), v =>
            {
                if (v) { _off.Remove(a.Id); if (SecurityKeep.Has(a.Name)) { SecurityKeep.Set(a.Name, false); W.Render(); return; } }
                else _off.Add(a.Id);
                UpdateSum();
            });
            g.Children.Add(c);
            g.Children.Add(At(AppIcons.For(a.DisplayIcon.Length > 0 ? a.DisplayIcon : null, 30, "bank"), 1));
            bool resident = S.Running != null && S.Running.Any(r => r.Owner == a || (r.Owner != null && r.Owner.Id == a.Id));
            var title = U.H(U.T(a.Name, 14, FontWeights.SemiBold),
                resident ? U.M(U.Chip("상주 중", Theme.Warn, Theme.WarnSoft, null, 11), 8, 0, 0, 0) : null,
                keep ? U.M(U.Chip("업무용으로 남김", Theme.Sub, Theme.Hover, "pin", 11), 8, 0, 0, 0) : null);
            var meta = string.Join(" · ", new[] { a.Publisher, string.IsNullOrEmpty(a.Version) ? null : "v" + a.Version, a.InstallDate == DateTime.MinValue ? null : Fmt.Date(a.InstallDate) + " 설치" }.Where(x => !string.IsNullOrEmpty(x)));
            var info = U.V(title, U.M(U.Sub(meta, 12), 0, 3, 0, 0), U.Explain(a.Role, keep ? "업무에 쓰려고 남겨 둔 프로그램이에요. '모두 지우기'에서 빠져요." : a.Impact));
            g.Children.Add(At(info, 2));
            var size = U.T(a.Size > 0 ? Fmt.Size(a.Size) : "", 13, FontWeights.SemiBold, Theme.B(Theme.Sub));
            size.HorizontalAlignment = HorizontalAlignment.Right;
            size.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(At(size, 3));
            var keepBtn = U.Btn(keep ? "남기기 취소" : "남기기", () =>
            {
                SecurityKeep.Set(a.Name, !keep);
                if (keep) _off.Remove(a.Id);
                W.Render();
            }, "Pill", null, keep ? "다시 '모두 지우기'에 넣어요" : "업무에 쓰는 프로그램이면 남겨 두고, 다음부터 고르기에서 빼요");
            keepBtn.FontSize = 12;
            keepBtn.Padding = new Thickness(12, 5, 12, 5);
            var acts = U.H(U.GlyphBtn(Emo.GGlobe, () => Shell.WebSearch(a.Name + " " + a.Publisher + " 무엇"), "웹 검색", 30), U.M(keepBtn, 4, 0, 0, 0));
            acts.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(At(acts, 4));
            return U.Row(g, null, 12, () => { c.IsChecked = c.IsChecked != true; });
        }

        private FrameworkElement TraceRow(SecurityTrace t)
        {
            var g = Columns(Px(34), Px(44), Star(), Px(86));
            var c = U.Check(Picked(t), v => { if (v) _traceOff.Remove(t.Key); else _traceOff.Add(t.Key); UpdateSum(); });
            g.Children.Add(c);
            var ic = Emo.Img(t.Kind == TraceKind.Certificate ? "lock" : t.Kind == TraceKind.Folder ? "folder" : "rocket", 26);
            ic.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(At(ic, 1));
            var title = U.H(U.T(t.Title, 14, FontWeights.SemiBold), U.M(U.Chip(t.KindLabel, Theme.Sub, Theme.Hover, null, 11), 8, 0, 0, 0),
                t.NeedsAdmin && !Env.IsAdmin ? U.M(U.AdminChip(), 6, 0, 0, 0) : null);
            string role, impact;
            switch (t.Kind)
            {
                case TraceKind.Certificate:
                    role = t.Owner + "이(가) 넣어 둔 루트 인증서예요. 이 프로그램이 PC 안에서 은행 사이트와 암호 통신을 하려고 넣어요.";
                    impact = "프로그램이 없으니 쓸 곳이 없어요. 지울 때 윈도우가 한 번 더 물어보면 '예'를 눌러 주세요.";
                    break;
                case TraceKind.Folder:
                    role = t.Owner + "을(를) 지운 뒤 남은 폴더예요.";
                    impact = "휴지통으로 보내요. 공동인증서 파일이 든 폴더는 찾지 않아요.";
                    break;
                default:
                    role = t.Startup != null && t.Startup.Missing ? "실행 파일이 없는데 자동 실행 목록에만 남은 항목이에요." : "설치 목록에는 없는데 부팅할 때 자동으로 실행되는 보안 프로그램이에요.";
                    impact = t.Startup != null && t.Startup.Missing ? "지워도 PC에 영향을 주지 않아요." : "자동 실행을 꺼요. 필요하면 '시작프로그램'에서 다시 켤 수 있어요.";
                    break;
            }
            var info = U.V(title, U.M(U.Sub(t.Detail, 12), 0, 3, 0, 0), U.Explain(role, impact));
            ((TextBlock)((StackPanel)info).Children[1]).TextTrimming = TextTrimming.CharacterEllipsis;
            g.Children.Add(At(info, 2));
            var size = U.T(t.Size > 0 ? Fmt.Size(t.Size) : "", 13, FontWeights.SemiBold, Theme.B(Theme.Sub));
            size.HorizontalAlignment = HorizontalAlignment.Right;
            size.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(At(size, 3));
            return U.Row(g, t.Path != null ? (Action)(() => Shell.ShowInExplorer(t.Path)) : null, 12, () => { c.IsChecked = c.IsChecked != true; });
        }

        /// <summary>지운 뒤 문제가 생기면 — 키보드·마우스, 인터넷</summary>
        private FrameworkElement FixCard()
        {
            var v = new StackPanel();
            List<string> broken;
            try { broken = S.Demo ? new List<string>() : FixTools.BrokenFilters(); } catch { broken = new List<string>(); }

            v.Children.Add(FixRow("keyboard", "키보드·마우스가 안 될 때",
                broken.Count > 0 ? "드라이버가 없는 키보드·마우스 설정이 " + broken.Count + "개 남아 있어요(" + string.Join(", ", broken) + "). 고친 뒤 PC를 다시 시작하면 돼요."
                                 : "지금은 문제없어요. 키보드 보안 프로그램을 지운 뒤 키보드가 안 되면 여기서 고쳐요.",
                broken.Count > 0 ? "고치기" : null, () =>
                {
                    if (!W.NeedAdmin("키보드·마우스 설정 고치기")) return;
                    var err = FixTools.FixFilters();
                    if (err != null) { Ask.Info("고치지 못했어요", err, "warn"); return; }
                    History.Add(new HistoryEntry { Kind = "키보드 설정 고침", Title = "드라이버가 없는 키보드·마우스 필터 정리", Detail = string.Join(", ", broken) });
                    Ask.Info("고쳤어요", "PC를 다시 시작하면 키보드와 마우스가 정상으로 돌아와요.", "check");
                    W.Render();
                }));
            v.Children.Add(U.Divider(4));
            v.Children.Add(FixRow("globe", "인터넷이 안 될 때",
                "보안 프로그램이 바꿔 둔 인터넷 설정(윈속)을 처음 상태로 되돌려요. PC를 다시 시작해야 적용돼요.",
                "초기화", () =>
                {
                    if (!Ask.Confirm("globe", "인터넷 설정을 초기화할까요?", "윈도우 기본 명령(netsh winsock reset)으로 인터넷 설정을 처음 상태로 되돌려요. 와이파이 비밀번호나 IP 설정은 그대로예요.", null, "초기화", false,
                        "초기화한 뒤 PC를 다시 시작해야 적용돼요.")) return;
                    if (!W.NeedAdmin("인터넷 설정 초기화")) return;
                    var err = FixTools.ResetWinsock();
                    if (err != null) { Ask.Info("초기화하지 못했어요", err, "warn"); return; }
                    History.Add(new HistoryEntry { Kind = "인터넷 설정 초기화", Title = "윈속 초기화", Detail = "netsh winsock reset" });
                    Ask.Info("초기화했어요", "PC를 다시 시작하면 적용돼요.", "check");
                }));
            var card = U.Card(v, 6);
            var wrap = U.V(GroupHead("지운 뒤 문제가 생기면"), card);
            return wrap;
        }

        private FrameworkElement FixRow(string emoji, string title, string desc, string btn, Action click)
        {
            var g = Columns(Px(44), Star(), Auto);
            var ic = Emo.Img(emoji, 26);
            ic.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(ic);
            g.Children.Add(At(U.V(U.T(title, 14, FontWeights.SemiBold), U.M(U.Sub(desc, 12.5, true), 0, 3, 0, 0)), 1));
            if (btn != null)
            {
                var b = U.Btn(btn, click, "Pill");
                b.Margin = new Thickness(12, 0, 0, 0);
                b.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(At(b, 2));
            }
            return U.M(new Border { Child = g, Padding = new Thickness(12, 10, 12, 10) }, 0, 0, 0, 0);
        }

        private void UpdateSum()
        {
            if (_sumText == null) return;
            int na = Apps().Count(Picked), nt = Traces().Count(Picked);
            long size = Apps().Where(Picked).Sum(a => a.Size) + Traces().Where(Picked).Sum(t => t.Size);
            var parts = new List<string>();
            if (na > 0) parts.Add("프로그램 " + na + "개");
            if (nt > 0) parts.Add("남은 흔적 " + nt + "개");
            _sumText.Text = parts.Count == 0 ? "지울 것을 골라 주세요" : string.Join(" · ", parts) + "를 지워요" + (size > 0 ? " · " + Fmt.Size(size) : "");
            if (_goBtn != null) _goBtn.IsEnabled = parts.Count > 0;
        }

        // ───────────── 모두 지우기 ─────────────
        private void RemoveAll()
        {
            var apps = Apps().Where(Picked).ToList();
            var traces = Traces().Where(Picked).ToList();
            if (apps.Count == 0 && traces.Count == 0) return;

            var items = apps.Select(a => a.Name + (a.Size > 0 ? " — " + Fmt.Size(a.Size) : "")).Concat(traces.Select(t => t.Title + " (" + t.KindLabel + ")")).ToList();
            var note = "보안 프로그램마다 제거 프로그램을 차례로 실행해요. 창 없이 지울 수 있는 것은 조용히 지우고, 끝나면 남은 인증서·폴더·자동 실행 항목도 함께 정리해요.";
            if (!Env.IsAdmin && apps.Any(a => a.IsMachine)) note += " 지금은 관리자 권한이 아니라서 프로그램마다 사용자 계정 컨트롤 창이 뜰 수 있어요.";
            if (!Ask.Confirm("trash", "은행·공공 보안 프로그램을 지울까요?", null, items, "지우기", true, note)) return;

            if (apps.Count > 0)
            {
                var open = S.Demo ? new List<string>() : Browsers.Open();
                if (open.Count > 0 && Ask.Confirm("globe", "열려 있는 브라우저를 닫을까요?",
                        string.Join("·", open) + "이(가) 열려 있어요. 브라우저가 보안 프로그램 파일을 쓰고 있으면 덜 지워져요.", null, "닫고 계속", false,
                        "닫아도 열린 탭은 다음에 브라우저를 켤 때 되살릴 수 있어요. '취소'를 누르면 닫지 않고 그대로 지워요."))
                {
                    int left = 0;
                    Work.Run(W, "브라우저를 닫는 중", () => { left = Browsers.Close(); return null; }, null);
                    if (left > 0) Ask.Info("일부 브라우저가 아직 열려 있어요", "저장하지 않은 내용이 있는지 확인하고 직접 닫아 주세요. 닫지 않아도 지우기는 계속해요.", "warn");
                }
                new UninstallDialog(W, apps, true).ShowDialog();
            }

            // 프로그램을 지운 뒤 다시 읽어, 새로 생긴 흔적까지 함께 정리
            List<InstalledApp> apps2 = S.Apps;
            List<StartupItem> st2 = S.Startups;
            List<SecurityTrace> after = traces;
            if (apps.Count > 0 && !S.Demo)
            {
                Work.Run(W, "남은 흔적을 찾는 중", () =>
                {
                    apps2 = AppScanner.Scan();
                    st2 = StartupScanner.Scan(true, true, apps2);
                    after = SecurityTraces.Scan(apps2, st2);
                    return null;
                }, null);
                var skipped = new HashSet<string>(_traceOff);
                after = after.Where(t => !skipped.Contains(t.Key)).ToList();
                var fresh = after.Where(t => !traces.Any(x => x.Key == t.Key)).ToList();
                if (fresh.Count > 0 && !Ask.Confirm("trash", "남은 흔적 " + fresh.Count + "개를 찾았어요", "지운 보안 프로그램이 남긴 것이에요. 함께 지울까요?",
                        fresh.Select(t => t.Title + " (" + t.KindLabel + ")").ToList(), "함께 지우기", true,
                        "인증서를 지울 때 윈도우가 한 번 더 물어보면 '예'를 눌러 주세요."))
                    after = after.Where(t => !fresh.Contains(t)).ToList();
            }

            var done = new List<string>();
            var errs = new List<string>();
            foreach (var t in after)
            {
                if (t.NeedsAdmin && !Env.IsAdmin) { errs.Add(t.Title + ": 관리자 권한이 필요해요"); continue; }
                string err = S.Demo ? null : SecurityTraces.Remove(t);
                if (err == null)
                {
                    done.Add(t.Title);
                    if (t.Kind == TraceKind.Startup && t.Startup != null && !t.Startup.Missing)
                        History.Add(new HistoryEntry { Kind = "시작프로그램 끄기", Title = t.Title, Detail = t.KindLabel, Undo = UndoKind.StartupOn, UndoData = t.Startup.Key });
                    else
                        History.Add(new HistoryEntry { Kind = "보안 흔적 정리", Title = t.Title, Detail = t.KindLabel + " · " + t.Owner, Freed = t.Size, ToRecycle = t.Kind == TraceKind.Folder });
                }
                else errs.Add(t.Title + ": " + err);
            }

            if (!S.Demo)
            {
                if (apps2 != null) S.Apps = apps2;
                if (st2 != null) S.Startups = st2;
                S.Traces = after.Where(t => !done.Contains(t.Title)).ToList();
                S.RescanApps();
                S.RescanRunning();
            }
            int removedApps = apps.Count(a => apps2 == null || !apps2.Any(x => x.Id == a.Id));
            var lines = new List<string>();
            if (apps.Count > 0) lines.Add("보안 프로그램 " + removedApps + "개를 지웠어요" + (removedApps < apps.Count ? " (" + (apps.Count - removedApps) + "개는 남았어요)" : "") + ".");
            if (done.Count > 0) lines.Add("남은 흔적 " + done.Count + "개를 정리했어요.");
            if (errs.Count > 0) lines.Add("정리하지 못한 것: " + string.Join(" / ", errs.Take(6)));
            lines.Add("PC를 다시 시작하면 남은 서비스까지 깨끗하게 내려가요.");
            S.LastNote = "은행·공공 보안 프로그램을 정리했어요";
            Ask.Info(errs.Count == 0 ? "보안 프로그램을 정리했어요" : "정리를 마쳤어요", string.Join("\n", lines), errs.Count == 0 ? "party" : "warn");
            _off.Clear();
            S.Notify();
        }
    }
}
