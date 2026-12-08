using System.Runtime.InteropServices;

namespace Novara.Services;


public static class ProcessIntegrity
{
    private const uint TokenQuery = 0x0008;
    private const int TokenIntegrityLevel = 25;

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(nint processHandle, uint desiredAccess, out nint tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(nint tokenHandle, int tokenInformationClass,
        nint tokenInformation, int tokenInformationLength, out int returnLength);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern nint GetSidSubAuthority(nint sid, uint subAuthorityIndex);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern nint GetSidSubAuthorityCount(nint sid);


    public static string Level => Detect();

    private static string Detect()
    {
        nint token = 0;
        nint buffer = 0;
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), TokenQuery, out token)) return "Unknown";
            GetTokenInformation(token, TokenIntegrityLevel, 0, 0, out var size);
            if (size <= 0) return "Unknown";
            buffer = Marshal.AllocHGlobal(size);
            if (!GetTokenInformation(token, TokenIntegrityLevel, buffer, size, out _)) return "Unknown";
            var sid = Marshal.ReadIntPtr(buffer);
            if (sid == 0) return "Unknown";
            var countPtr = GetSidSubAuthorityCount(sid);
            if (countPtr == 0) return "Unknown";
            var count = Marshal.ReadByte(countPtr);
            if (count == 0) return "Unknown";
            var ridPtr = GetSidSubAuthority(sid, (uint)(count - 1));
            if (ridPtr == 0) return "Unknown";
            var rid = (uint)Marshal.ReadInt32(ridPtr);
            return FilePathDragDiagnostics.LevelFromRid(rid);
        }
        catch
        {
            return "Unknown";
        }
        finally
        {
            if (buffer != 0) Marshal.FreeHGlobal(buffer);
            if (token != 0) CloseHandle(token);
        }
    }
}
