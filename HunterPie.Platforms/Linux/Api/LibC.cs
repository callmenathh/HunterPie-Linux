using System.Runtime.InteropServices;

namespace HunterPie.Platforms.Linux.Api;

internal static class LibC
{
    [StructLayout(LayoutKind.Sequential)]
    public struct IoVec
    {
        public IntPtr Base;
        public UIntPtr Length;
    }

    public const int EPERM = 1;
    public const int ESRCH = 3;
    public const int EFAULT = 14;

    [DllImport("libc", SetLastError = true)]
    public static extern IntPtr process_vm_readv(
        int pid,
        IoVec[] localIov,
        UIntPtr localIovCount,
        IoVec[] remoteIov,
        UIntPtr remoteIovCount,
        UIntPtr flags
    );
}
