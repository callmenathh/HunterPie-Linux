using System.Text;

namespace HunterPie.Platforms.Linux.Process;

/// <summary>
/// Minimal PE parser that reads the FileVersion out of a Windows executable's VS_VERSIONINFO
/// resource. FileVersionInfo can't do this for native PE files on Linux.
/// </summary>
internal static class PeVersionReader
{
    private const int RT_VERSION = 16;
    private const uint VS_FIXEDFILEINFO_SIGNATURE = 0xFEEF04BD;

    private static readonly Dictionary<string, (DateTime, string?)> Cache = new();

    public static string? GetFileVersion(string path)
    {
        try
        {
            DateTime mtime = File.GetLastWriteTimeUtc(path);

            lock (Cache)
                if (Cache.TryGetValue(path, out (DateTime Time, string? Version) cached) && cached.Time == mtime)
                    return cached.Version;

            string? version = ReadVersion(path);

            lock (Cache)
                Cache[path] = (mtime, version);

            return version;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Reads the PE OptionalHeader.ImageBase (preferred load address).</summary>
    public static long? GetImageBase(string path)
    {
        try
        {
            using FileStream fs = File.OpenRead(path);
            using var reader = new BinaryReader(fs);

            (long optionalHeader, bool is64, _, _) = ReadHeaders(reader);
            fs.Seek(optionalHeader + (is64 ? 24 : 28), SeekOrigin.Begin);

            return is64 ? reader.ReadInt64() : reader.ReadUInt32();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static (long OptionalHeader, bool Is64, int SectionCount, long SectionTable) ReadHeaders(BinaryReader reader)
    {
        Stream fs = reader.BaseStream;

        if (reader.ReadUInt16() != 0x5A4D) // MZ
            throw new InvalidDataException("Not a PE file");

        fs.Seek(0x3C, SeekOrigin.Begin);
        int peOffset = reader.ReadInt32();
        fs.Seek(peOffset, SeekOrigin.Begin);

        if (reader.ReadUInt32() != 0x00004550) // PE\0\0
            throw new InvalidDataException("Invalid PE signature");

        reader.ReadUInt16(); // machine
        int sectionCount = reader.ReadUInt16();
        fs.Seek(12, SeekOrigin.Current);
        int optionalHeaderSize = reader.ReadUInt16();
        reader.ReadUInt16(); // characteristics

        long optionalHeader = fs.Position;
        bool is64 = reader.ReadUInt16() == 0x20B;

        return (optionalHeader, is64, sectionCount, optionalHeader + optionalHeaderSize);
    }

    private static string? ReadVersion(string path)
    {
        using FileStream fs = File.OpenRead(path);
        using var reader = new BinaryReader(fs);

        (long optionalHeader, bool is64, int sectionCount, long sectionTable) = ReadHeaders(reader);

        // DataDirectory[2] = resource table
        long dataDirectories = optionalHeader + (is64 ? 112 : 96);
        fs.Seek(dataDirectories + (2 * 8), SeekOrigin.Begin);
        uint resourceRva = reader.ReadUInt32();

        if (resourceRva == 0)
            return null;

        var sections = new List<(uint Va, uint Size, uint Raw)>();
        fs.Seek(sectionTable, SeekOrigin.Begin);
        for (int i = 0; i < sectionCount; i++)
        {
            reader.ReadBytes(8); // name
            uint virtualSize = reader.ReadUInt32();
            uint va = reader.ReadUInt32();
            uint rawSize = reader.ReadUInt32();
            uint raw = reader.ReadUInt32();
            reader.ReadBytes(16);
            sections.Add((va, Math.Max(virtualSize, rawSize), raw));
        }

        long RvaToOffset(uint rva)
        {
            foreach ((uint va, uint size, uint raw) in sections)
                if (rva >= va && rva < va + size)
                    return rva - va + raw;

            throw new InvalidDataException($"RVA {rva:X} is not in any section");
        }

        long resourceBase = RvaToOffset(resourceRva);

        // Walk: type (RT_VERSION) -> first name -> first language -> data entry
        uint? FindEntry(long directory, int? id)
        {
            fs.Seek(directory + 12, SeekOrigin.Begin);
            int named = reader.ReadUInt16();
            int ids = reader.ReadUInt16();

            for (int i = 0; i < named + ids; i++)
            {
                uint name = reader.ReadUInt32();
                uint offset = reader.ReadUInt32();

                if (id is null || ((name & 0x80000000) == 0 && name == id))
                    return offset;
            }

            return null;
        }

        uint? typeEntry = FindEntry(resourceBase, RT_VERSION);
        if (typeEntry is not { } t || (t & 0x80000000) == 0)
            return null;

        uint? nameEntry = FindEntry(resourceBase + (t & 0x7FFFFFFF), null);
        if (nameEntry is not { } n || (n & 0x80000000) == 0)
            return null;

        uint? langEntry = FindEntry(resourceBase + (n & 0x7FFFFFFF), null);
        if (langEntry is not { } l || (l & 0x80000000) != 0)
            return null;

        fs.Seek(resourceBase + l, SeekOrigin.Begin);
        uint dataRva = reader.ReadUInt32();
        int dataSize = reader.ReadInt32();

        fs.Seek(RvaToOffset(dataRva), SeekOrigin.Begin);
        byte[] blob = reader.ReadBytes(dataSize);

        return ReadStringValue(blob, "FileVersion") ?? ReadFixedVersion(blob);
    }

    private static string? ReadStringValue(byte[] blob, string key)
    {
        byte[] needle = Encoding.Unicode.GetBytes(key + "\0");
        int index = blob.AsSpan().IndexOf(needle);

        if (index < 0)
            return null;

        int valueStart = index + needle.Length;
        valueStart = (valueStart + 3) & ~3; // values are 32-bit aligned

        int end = valueStart;
        while (end + 1 < blob.Length && (blob[end] != 0 || blob[end + 1] != 0))
            end += 2;

        string value = Encoding.Unicode.GetString(blob, valueStart, end - valueStart).Trim();

        return value.Length == 0 ? null : value;
    }

    private static string? ReadFixedVersion(byte[] blob)
    {
        for (int i = 0; i + 16 <= blob.Length; i += 4)
        {
            if (BitConverter.ToUInt32(blob, i) != VS_FIXEDFILEINFO_SIGNATURE)
                continue;

            uint ms = BitConverter.ToUInt32(blob, i + 8);
            uint ls = BitConverter.ToUInt32(blob, i + 12);

            return $"{ms >> 16}.{ms & 0xFFFF}.{ls >> 16}.{ls & 0xFFFF}";
        }

        return null;
    }
}
