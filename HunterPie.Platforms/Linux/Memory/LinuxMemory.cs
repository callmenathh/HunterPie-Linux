using HunterPie.Core.Domain.Memory;
using HunterPie.Core.Observability.Logging;
using HunterPie.Core.Utils;
using HunterPie.Platforms.Linux.Api;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;

namespace HunterPie.Platforms.Linux.Memory;

/// <summary>
/// Reads/writes memory of a Wine/Proton process from the Linux side.
/// Reads use process_vm_readv; writes go through /proc/[pid]/mem, which ignores
/// page protection (so InjectAsmAsync doesn't need VirtualProtectEx).
/// Both require ptrace access to the game (see docs/LINUX.md).
/// </summary>
internal class LinuxMemory(int pid) : IMemoryAsync
{
    private readonly ILogger _logger = LoggerFactory.Create();
    private readonly ArrayPool<byte> _bufferPool = ArrayPool<byte>.Shared;
    private bool _hasLoggedPermissionError;

    public int Pid { get; } = pid;

    /// <summary>
    /// Reads <paramref name="length"/> bytes into <paramref name="destination"/>.
    /// On failure (or partial read) the unread tail is zero-filled, mimicking a failed ReadProcessMemory into a fresh buffer.
    /// </summary>
    public bool ReadRaw(IntPtr address, IntPtr destination, int length)
    {
        if (length <= 0)
            return true;

        var local = new[] { new LibC.IoVec { Base = destination, Length = (UIntPtr)length } };
        var remote = new[] { new LibC.IoVec { Base = address, Length = (UIntPtr)length } };

        long read = (long)LibC.process_vm_readv(Pid, local, 1, remote, 1, 0);

        if (read == length)
            return true;

        if (read < 0)
        {
            int errno = Marshal.GetLastPInvokeError();

            if (errno == LibC.EPERM && !_hasLoggedPermissionError)
            {
                _hasLoggedPermissionError = true;
                _logger.Error(
                    "process_vm_readv: permission denied. HunterPie needs ptrace access to the game. " +
                    "Either launch the game through 'hunterpie-launch %command%' or set kernel.yama.ptrace_scope=0 (see docs/LINUX.md).");
            }

            read = 0;
        }

        unsafe
        {
            new Span<byte>((byte*)destination + read, length - (int)read).Clear();
        }

        return false;
    }

    public bool ReadRaw(IntPtr address, byte[] buffer, int length)
    {
        GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            return ReadRaw(address, handle.AddrOfPinnedObject(), length);
        }
        finally
        {
            handle.Free();
        }
    }

    public Task<string> ReadAsync(IntPtr address, int length, Encoding? encoding = null)
    {
        byte[] buffer = _bufferPool.Rent(length);

        try
        {
            ReadRaw(address, buffer, length);

            string raw = (encoding ?? Encoding.UTF8).GetString(buffer, 0, length);
            int nullCharIndex = raw.IndexOf('\x00');

            return Task.FromResult(nullCharIndex < 0 ? raw : raw[..nullCharIndex]);
        }
        finally
        {
            _bufferPool.Return(buffer, true);
        }
    }

    public async Task<T> ReadAsync<T>(IntPtr address) where T : struct => (await ReadAsync<T>(address, 1))[0];

    public Task<T[]> ReadAsync<T>(IntPtr address, int count) where T : struct
    {
        if (count <= 0)
            return Task.FromResult(Array.Empty<T>());

        return Task.FromResult(
            typeof(T).IsPrimitive
                ? ReadPrimitive<T>(address, count)
                : ReadStructure<T>(address, count)
        );
    }

    public async Task<IntPtr> ReadAsync(IntPtr address, int[] offsets)
    {
        foreach (int offset in offsets)
        {
            IntPtr nextAddress = await ReadAsync<IntPtr>(address);

            if (nextAddress == IntPtr.Zero)
                return IntPtr.Zero;

            address = nextAddress + offset;
        }

        return address;
    }

    public async Task<IntPtr> ReadPtrAsync(IntPtr address, int[] offsets)
    {
        foreach (int offset in offsets)
        {
            IntPtr nextAddress = await ReadAsync<IntPtr>(address + offset);

            if (nextAddress == IntPtr.Zero)
                return IntPtr.Zero;

            address = nextAddress;
        }

        return address;
    }

    public async Task<T> DerefAsync<T>(IntPtr address, int[] offsets) where T : struct
    {
        IntPtr valuePtr = await ReadAsync(address, offsets);

        return valuePtr == IntPtr.Zero ? default : await ReadAsync<T>(valuePtr);
    }

    public async Task<T> DerefPtrAsync<T>(IntPtr address, int[] offsets) where T : struct
    {
        IntPtr valuePtr = await ReadPtrAsync(address, offsets);

        return valuePtr == IntPtr.Zero ? default : await ReadAsync<T>(valuePtr);
    }

    public async Task WriteAsync<T>(IntPtr address, T[] data) where T : struct
    {
        byte[] buffer = MarshalHelper.StructureToBuffer(data);

        await Task.Run(() =>
        {
            using var mem = new FileStream($"/proc/{Pid}/mem", FileMode.Open, FileAccess.Write, FileShare.ReadWrite, 1);
            mem.Seek(address, SeekOrigin.Begin);
            mem.Write(buffer, 0, buffer.Length);
        });
    }

    // /proc/[pid]/mem writes bypass page protection, no need to change it first.
    public Task InjectAsmAsync(IntPtr address, byte[] asm) => WriteAsync(address, asm);

    public Task InjectAsync(string dll) =>
        throw new PlatformNotSupportedException(
            "DLL injection (HunterPie.Native) is not supported on Linux yet. It is only used by Monster Hunter World's native features.");

    private T[] ReadPrimitive<T>(IntPtr address, int count) where T : struct
    {
        var buffer = new T[count];
        GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            ReadRaw(address, handle.AddrOfPinnedObject(), Marshal.SizeOf<T>() * count);
        }
        finally
        {
            handle.Free();
        }

        return buffer;
    }

    private T[] ReadStructure<T>(IntPtr address, int count) where T : struct
    {
        int byteCount = Marshal.SizeOf<T>() * count;
        IntPtr buffer = Marshal.AllocHGlobal(byteCount);

        try
        {
            ReadRaw(address, buffer, byteCount);
            return MarshalHelper.BufferToStructures<T>(buffer, count);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
