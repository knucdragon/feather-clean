using System;
using System.Runtime.CompilerServices;

namespace FeatherClean.Core
{
    /// <summary>스토어(Appx/MSIX) 앱을 윈도 패키지 관리자 API로 지움 — 지금 사용자 것만, 관리자 권한 필요 없음</summary>
    public static class StoreRemover
    {
        /// <summary>성공하면 null, 실패하면 이유</summary>
        public static string Remove(string packageFullName)
        {
            try { return RemoveCore(packageFullName); }
            catch (Exception ex) { return ex.GetType().Name + ": " + ex.Message; } // WinRT를 못 불러오는 환경 포함
        }

#if MCS_CHECK
        // 리눅스 문법 검사(mcs)에는 WinRT 참조가 없어서 자리만 둠 — 실제 빌드(msbuild)는 아래 코드를 씀
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string RemoveCore(string packageFullName) { return "검사용 빌드"; }
#else
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string RemoveCore(string packageFullName)
        {
            var pm = new Windows.Management.Deployment.PackageManager();
            var task = System.WindowsRuntimeSystemExtensions.AsTask(pm.RemovePackageAsync(packageFullName));
            if (!task.Wait(TimeSpan.FromMinutes(5))) return "시간 초과";
            var r = task.Result;
            return r.IsRegistered ? (r.ErrorText ?? "지우지 못함") : null;
        }
#endif
    }
}
