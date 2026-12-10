using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading;

namespace FeatherClean.Core
{
    public sealed class AutoCleanState
    {
        public bool On;
        public bool Weekly;          // false면 매달
        public DateTime Next = DateTime.MinValue;
        public string Error;
    }

    /// <summary>
    /// 예약 정리 — 상주하지 않고 윈도우 작업 스케줄러에 '한 번 실행하고 끝나는' 작업만 등록함.
    /// 정해진 때 FeatherClean.exe /autoclean 이 창 없이 켜져 안전한 항목만 비우고 바로 꺼짐.
    /// </summary>
    public static class AutoClean
    {
        public const string TaskName = "FeatherClean AutoClean";
        public const string Arg = "/autoclean";

        // 예약 정리에 넣는 것 — 사용자 권한으로 지울 수 있고 되돌릴 일이 없는 캐시만 (휴지통·다운로드·개발 도구는 넣지 않음)
        public static readonly string[] Items = { "temp-user", "wer-user", "chrome", "edge", "whale", "brave", "firefox", "gpu", "discord", "teams", "steamweb" };

        public static bool Notify { get { return Settings.Bool("autoCleanNotify", true); } set { Settings.Set("autoCleanNotify", value); } }

        public static AutoCleanState Read()
        {
            var st = new AutoCleanState { Weekly = Settings.Get("autoCleanFreq", "month") == "week" };
            if (!Env.IsWindows) return st;
            dynamic svc = null;
            try
            {
                var t = Type.GetTypeFromProgID("Schedule.Service");
                svc = Activator.CreateInstance(t);
                svc.Connect();
                dynamic task = svc.GetFolder("\\").GetTask(TaskName);
                st.On = task.Enabled;
                DateTime next = task.NextRunTime;
                if (next.Year > 2000) st.Next = next;
            }
            catch (Exception ex)
            {
                if (ex.HResult != unchecked((int)0x80070002)) st.Error = ex.Message; // 작업 없음은 오류가 아님
            }
            finally { if (svc != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(svc); }
            return st;
        }

        /// <summary>작업 등록 (같은 이름이 있으면 바꿈). 성공이면 null</summary>
        public static string Enable(bool weekly)
        {
            Settings.Set("autoCleanFreq", weekly ? "week" : "month");
            var xml = TaskXml(weekly, Env.ExePath);
            dynamic svc = null;
            try
            {
                var t = Type.GetTypeFromProgID("Schedule.Service");
                svc = Activator.CreateInstance(t);
                svc.Connect();
                dynamic folder = svc.GetFolder("\\");
                folder.RegisterTask(TaskName, xml, 6, null, null, 3, null); // 6 = 만들거나 바꿈, 3 = 로그인한 사용자로
                return null;
            }
            catch (Exception ex)
            {
                Log.Write("예약 정리 등록(COM) 실패: " + ex.Message);
                return RegisterBySchtasks(xml);
            }
            finally { if (svc != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(svc); }
        }

        /// <summary>COM이 막힌 PC용 — 윈도우 기본 명령 schtasks로 같은 내용을 등록</summary>
        private static string RegisterBySchtasks(string xml)
        {
            var file = Path.Combine(Path.GetTempPath(), "featherclean-task.xml");
            try
            {
                File.WriteAllText(file, xml, Encoding.Unicode);
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/Create /F /TN \"" + TaskName + "\" /XML \"" + file + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                using (var p = Process.Start(psi))
                {
                    var err = p.StandardError.ReadToEnd();
                    p.WaitForExit(20000);
                    return p.ExitCode == 0 ? null : (string.IsNullOrWhiteSpace(err) ? "등록하지 못했어요 (" + p.ExitCode + ")" : err.Trim());
                }
            }
            catch (Exception ex) { return ex.Message; }
            finally { try { File.Delete(file); } catch { } }
        }

        public static string Disable()
        {
            dynamic svc = null;
            try
            {
                var t = Type.GetTypeFromProgID("Schedule.Service");
                svc = Activator.CreateInstance(t);
                svc.Connect();
                svc.GetFolder("\\").DeleteTask(TaskName, 0);
                return null;
            }
            catch (Exception ex) { return ex.HResult == unchecked((int)0x80070002) ? null : ex.Message; } // 이미 없으면 그대로 성공
            finally { if (svc != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(svc); }
        }

        /// <summary>작업 스케줄러에 넣을 XML — 놓친 때는 PC를 켜면 바로 실행, 배터리에서도 실행, 30분 넘으면 멈춤</summary>
        public static string TaskXml(bool weekly, string exe)
        {
            var start = DateTime.Today.AddDays(1).AddHours(12).AddMinutes(30);
            string sched;
            if (weekly)
            {
                sched = "<ScheduleByWeek><WeeksInterval>1</WeeksInterval><DaysOfWeek><Monday /></DaysOfWeek></ScheduleByWeek>";
                while (start.DayOfWeek != DayOfWeek.Monday) start = start.AddDays(1);
            }
            else
            {
                sched = "<ScheduleByMonth><DaysOfMonth><Day>1</Day></DaysOfMonth><Months><January /><February /><March /><April /><May /><June /><July /><August /><September /><October /><November /><December /></Months></ScheduleByMonth>";
                start = new DateTime(start.Year, start.Month, 1, 12, 30, 0);
                if (start <= DateTime.Now) start = start.AddMonths(1);
            }
            string sid = "";
            try { sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; } catch { }
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n");
            sb.Append("<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\n");
            sb.Append("<RegistrationInfo><Author>깃털클리너</Author><Description>깃털클리너 예약 정리 — 임시 파일·캐시처럼 지워도 되는 것만 비우고 바로 끝나요.</Description></RegistrationInfo>\n");
            sb.Append("<Triggers><CalendarTrigger><StartBoundary>" + start.ToString("yyyy-MM-ddTHH:mm:ss") + "</StartBoundary><Enabled>true</Enabled>" + sched + "</CalendarTrigger></Triggers>\n");
            sb.Append("<Principals><Principal id=\"Author\">" + (sid.Length > 0 ? "<UserId>" + sid + "</UserId>" : "") + "<LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\n");
            sb.Append("<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>");
            sb.Append("<AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>");
            sb.Append("<IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings><AllowStartOnDemand>true</AllowStartOnDemand>");
            sb.Append("<Enabled>true</Enabled><Hidden>false</Hidden><RunOnlyIfIdle>false</RunOnlyIfIdle><WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT30M</ExecutionTimeLimit><Priority>7</Priority></Settings>\n");
            sb.Append("<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>" + Arg + "</Arguments></Exec></Actions>\n");
            sb.Append("</Task>");
            return sb.ToString();
        }

        /// <summary>정리할 항목 — 예약 정리 목록에 있고, 관리자 권한이 필요 없고, 지울 것이 있는 것</summary>
        public static List<JunkItem> Plan()
        {
            var list = JunkCatalog.Build(new List<InstalledApp>()).Where(j => Items.Contains(j.Id) && !j.NeedsAdmin && j.Safe).ToList();
            foreach (var j in list) JunkCatalog.Measure(j);
            return list.Where(j => j.HasAnything && !j.Blocked).ToList();
        }

        /// <summary>/autoclean — 창 없이 정리하고 기록을 남김. 비운 크기를 돌려줌</summary>
        public static long Run()
        {
            long freed = 0;
            var names = new List<string>();
            try
            {
                foreach (var j in Plan())
                {
                    var r = JunkCatalog.Clean(j, CancellationToken.None);
                    if (r.Freed > 0) { freed += r.Freed; names.Add(j.Name); }
                }
                History.Add(new HistoryEntry { Kind = "예약 정리", Title = "예약 정리로 " + Fmt.Size(freed) + " 비움", Detail = names.Count == 0 ? "비울 것이 없었어요" : string.Join(", ", names.Take(6)), Freed = freed });
                Settings.Set("autoCleanLast", DateTime.Now.ToString("o") + "|" + freed);
                Log.Write("예약 정리 " + Fmt.Size(freed) + " · " + string.Join(", ", names));
            }
            catch (Exception ex) { Log.Write("예약 정리 실패: " + ex); }
            return freed;
        }

        /// <summary>마지막으로 예약 정리한 때와 비운 크기</summary>
        public static string LastText()
        {
            var v = Settings.Get("autoCleanLast", "");
            var parts = v.Split('|');
            DateTime t;
            long n;
            if (parts.Length != 2 || !DateTime.TryParse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out t) || !long.TryParse(parts[1], out n)) return null;
            return Fmt.Date(t) + " " + t.ToString("HH:mm") + "에 " + Fmt.Size(n) + " 비웠어요";
        }

        /// <summary>정리한 뒤 알림 영역에 잠깐 알림 (윈도우 알림으로 보임) — 몇 초 뒤 사라지고 프로그램도 꺼짐</summary>
        public static void ShowNotice(long freed)
        {
            if (!Notify || freed <= 0) return;
            try
            {
                using (var icon = new System.Windows.Forms.NotifyIcon())
                {
                    try { icon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Env.ExePath); } catch { icon.Icon = System.Drawing.SystemIcons.Information; }
                    icon.Text = "깃털클리너";
                    icon.Visible = true;
                    icon.ShowBalloonTip(6000, "깃털클리너 예약 정리", Fmt.Size(freed) + "를 비웠어요. 임시 파일·캐시만 지웠어요.", System.Windows.Forms.ToolTipIcon.None);
                    var until = DateTime.Now.AddSeconds(7);
                    while (DateTime.Now < until) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(100); }
                    icon.Visible = false;
                }
            }
            catch (Exception ex) { Log.Write("예약 정리 알림 실패: " + ex.Message); }
        }
    }
}
