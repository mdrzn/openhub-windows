using System;
using System.Runtime.InteropServices;
namespace OpenHub.Core.Profiles;

public static class GHubDatabase
{
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)] static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int n, out IntPtr stmt, IntPtr tail);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt, int col);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    public static Catalog Read()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LGHUB", "settings.db");
        if (!OperatingSystem.IsWindows() || !File.Exists(path)) throw new FileNotFoundException("G HUB database unavailable.");
        IntPtr db, stmt = IntPtr.Zero;
        if (sqlite3_open_v2(System.Text.Encoding.UTF8.GetBytes(path + "\0"), out db, 1, IntPtr.Zero) != 0) { sqlite3_close(db); throw new IOException("Cannot open G HUB in read-only mode."); }
        try
        {
            if (sqlite3_prepare16_v2(db, "select cast(file as text) from data limit 1", -1, out stmt, IntPtr.Zero) != 0 || sqlite3_step(stmt) != 100) throw new IOException("Cannot read the active G HUB settings.");
            return Import.Parse(Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? throw new InvalidDataException());
        }
        finally { if (stmt != IntPtr.Zero) sqlite3_finalize(stmt); sqlite3_close(db); }
    }
}
