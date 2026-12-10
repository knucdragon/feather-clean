using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace FeatherClean.Core
{
    /// <summary>
    /// 윈도우에 들어 있는 SQLite(System32\winsqlite3.dll)를 그대로 씀 — 따로 DLL을 넣지 않아 설치 파일이 커지지 않음.
    /// 브라우저 쿠키 파일(SQLite)을 읽고 지우는 데만 씀.
    /// </summary>
    public sealed class Sqlite : IDisposable
    {
        private const string Dll = "winsqlite3.dll";
        private const int SQLITE_OK = 0, SQLITE_ROW = 100, SQLITE_DONE = 101;
        private const int OPEN_READONLY = 0x1, OPEN_READWRITE = 0x2, OPEN_CREATE = 0x4;
        private static readonly IntPtr Transient = new IntPtr(-1);

        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern int sqlite3_close_v2(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] private static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int nBytes, out IntPtr stmt, IntPtr tail);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern int sqlite3_reset(IntPtr stmt);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern IntPtr sqlite3_column_text16(IntPtr stmt, int col);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern long sqlite3_column_int64(IntPtr stmt, int col);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] private static extern int sqlite3_bind_text16(IntPtr stmt, int idx, string value, int nBytes, IntPtr destructor);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern int sqlite3_changes(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] private static extern IntPtr sqlite3_errmsg16(IntPtr db);

        private IntPtr _db;

        public static bool Available
        {
            get { return Env.IsWindows && File.Exists(Path.Combine(Environment.SystemDirectory, Dll)); }
        }

        private Sqlite(IntPtr db) { _db = db; }

        /// <summary>열기. 브라우저가 파일을 쥐고 있으면 예외 (IOException)</summary>
        public static Sqlite Open(string path, bool write, bool create = false)
        {
            if (!Available) throw new NotSupportedException("이 윈도우에는 SQLite가 없어요");
            var name = Encoding.UTF8.GetBytes(path + "\0");
            IntPtr db;
            int flags = write ? OPEN_READWRITE : OPEN_READONLY;
            if (create) flags |= OPEN_CREATE;
            int rc = sqlite3_open_v2(name, out db, flags, IntPtr.Zero);
            if (rc != SQLITE_OK)
            {
                var msg = db != IntPtr.Zero ? Err(db) : "열지 못함 (" + rc + ")";
                if (db != IntPtr.Zero) sqlite3_close_v2(db);
                throw new IOException(msg);
            }
            sqlite3_busy_timeout(db, 2000);
            return new Sqlite(db);
        }

        private static string Err(IntPtr db)
        {
            try { var p = sqlite3_errmsg16(db); return p == IntPtr.Zero ? "SQLite 오류" : Marshal.PtrToStringUni(p); }
            catch { return "SQLite 오류"; }
        }

        private IntPtr Prepare(string sql)
        {
            IntPtr st;
            int rc = sqlite3_prepare16_v2(_db, sql, -1, out st, IntPtr.Zero);
            if (rc != SQLITE_OK) throw new IOException(Err(_db) + " — " + sql);
            return st;
        }

        /// <summary>명령 실행 (결과 줄 없음). 바뀐 줄 수를 돌려줌</summary>
        public int Exec(string sql, params string[] args)
        {
            var st = Prepare(sql);
            try
            {
                for (int i = 0; i < args.Length; i++) sqlite3_bind_text16(st, i + 1, args[i], -1, Transient);
                int rc;
                while ((rc = sqlite3_step(st)) == SQLITE_ROW) { }
                if (rc != SQLITE_DONE) throw new IOException(Err(_db));
                return sqlite3_changes(_db);
            }
            finally { sqlite3_finalize(st); }
        }

        /// <summary>같은 명령을 값만 바꿔 여러 번 (한 묶음 안에서)</summary>
        public int ExecMany(string sql, IEnumerable<string> values)
        {
            var st = Prepare(sql);
            int total = 0;
            try
            {
                foreach (var v in values)
                {
                    sqlite3_reset(st);
                    sqlite3_bind_text16(st, 1, v, -1, Transient);
                    int rc = sqlite3_step(st);
                    if (rc != SQLITE_DONE && rc != SQLITE_ROW) throw new IOException(Err(_db));
                    total += sqlite3_changes(_db);
                }
                return total;
            }
            finally { sqlite3_finalize(st); }
        }

        /// <summary>줄마다 첫째 열(글자)과 둘째 열(숫자)을 읽음 — 예: SELECT host_key, COUNT(*) …</summary>
        public List<KeyValuePair<string, long>> Pairs(string sql)
        {
            var list = new List<KeyValuePair<string, long>>();
            var st = Prepare(sql);
            try
            {
                int rc;
                while ((rc = sqlite3_step(st)) == SQLITE_ROW)
                {
                    var p = sqlite3_column_text16(st, 0);
                    var s = p == IntPtr.Zero ? "" : Marshal.PtrToStringUni(p);
                    list.Add(new KeyValuePair<string, long>(s, sqlite3_column_int64(st, 1)));
                }
                if (rc != SQLITE_DONE) throw new IOException(Err(_db));
            }
            finally { sqlite3_finalize(st); }
            return list;
        }

        public void Dispose()
        {
            if (_db != IntPtr.Zero) { sqlite3_close_v2(_db); _db = IntPtr.Zero; }
        }
    }
}
