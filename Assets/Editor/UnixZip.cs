using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

/// <summary>
/// Writes a zip that keeps the Unix permissions of a Mac or Linux build made on Windows. Windows has no executable
/// flag, so a build copied or zipped from there reaches a Mac or a Linux machine with a program that does not start;
/// Unity's manual says to set the flag on the Mac before opening the app. Here every program - a Mac or Linux
/// executable or library, found by its first bytes - is stored with mode 755 and every other file with 644, in a zip
/// marked as made on Unix, which is what the Mac's Archive Utility and unzip read the modes from. System.IO.Compression's
/// ZipArchive cannot be used for this: it marks the zip as made on Windows when it runs there.
/// </summary>
public static class UnixZip
{
    /// <summary>
    /// Zips <paramref name="folder"/> into <paramref name="zipPath"/>, the folder itself the zip's top entry
    /// (UnityUnderground.app/Contents/... for a Mac app). A folder named ..._DoNotShip, Unity's debugging symbols
    /// beside a build, stays out. Returns how many files went in.
    /// </summary>
    public static int Create(string folder, string zipPath)
    {
        folder = Path.GetFullPath(folder).TrimEnd('\\', '/');
        string top = Path.GetFileName(folder);
        var entries = new List<Entry>();
        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        using (var zip = new FileStream(zipPath, FileMode.CreateNew, FileAccess.Write))
        {
            AddDirectory(zip, entries, top + "/", Directory.GetLastWriteTime(folder));
            var directories = new List<string>(Directory.GetDirectories(folder, "*", SearchOption.AllDirectories));
            directories.RemoveAll(d => NotShipped(folder, d));
            directories.Sort(StringComparer.Ordinal);
            foreach (string directory in directories)
            {
                AddDirectory(zip, entries, top + "/" + Relative(folder, directory) + "/", Directory.GetLastWriteTime(directory));
            }
            var files = new List<string>(Directory.GetFiles(folder, "*", SearchOption.AllDirectories));
            files.RemoveAll(f => NotShipped(folder, f));
            files.Sort(StringComparer.Ordinal);
            foreach (string file in files)
            {
                AddFile(zip, entries, top + "/" + Relative(folder, file), file);
            }
            WriteCentralDirectory(zip, entries);
        }
        return entries.FindAll(e => !e.IsDirectory).Count;
    }

    /// <summary>A Mach-O (thin, 32 or 64 bit, either byte order, or universal), an ELF file, or a script with #!.</summary>
    public static bool IsProgram(string file)
    {
        var head = new byte[4];
        using (var stream = File.OpenRead(file))
        {
            if (stream.Read(head, 0, 4) < 4)
            {
                return false;
            }
        }
        uint magic = (uint)(head[0] << 24 | head[1] << 16 | head[2] << 8 | head[3]);
        switch (magic)
        {
            case 0xFEEDFACE:
            case 0xFEEDFACF:
            case 0xCEFAEDFE:
            case 0xCFFAEDFE:
            case 0xCAFEBABE:
            case 0x7F454C46: // \x7fELF
                return true;
        }
        return head[0] == '#' && head[1] == '!';
    }

    private sealed class Entry
    {
        public string Name;
        public bool IsDirectory;
        public ushort Method;
        public ushort Flags;
        public uint Mode;
        public ushort DosTime;
        public ushort DosDate;
        public uint Crc;
        public uint CompressedSize;
        public uint Size;
        public uint Offset;
    }

    private const ushort VersionNeeded = 20;
    private const ushort MadeByUnix = 3 << 8 | 20;
    private const ushort Utf8Names = 1 << 11;
    private const ushort SizesAfterData = 1 << 3;

    private static bool NotShipped(string folder, string path)
    {
        foreach (string part in Relative(folder, path).Split('/'))
        {
            if (part.EndsWith("_DoNotShip", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static string Relative(string folder, string path)
    {
        return path.Substring(folder.Length + 1).Replace('\\', '/');
    }

    private static void AddDirectory(FileStream zip, List<Entry> entries, string name, DateTime time)
    {
        var entry = new Entry { Name = name, IsDirectory = true, Mode = 0x41ED /* 040755 */, Flags = Utf8Names, Offset = Offset(zip) };
        DosTime(time, entry);
        WriteLocalHeader(zip, entry);
        entries.Add(entry);
    }

    private static void AddFile(FileStream zip, List<Entry> entries, string name, string file)
    {
        var entry = new Entry
        {
            Name = name,
            Mode = IsProgram(file) ? 0x81EDu /* 0100755 */ : 0x81A4u /* 0100644 */,
            Offset = Offset(zip)
        };
        DosTime(File.GetLastWriteTime(file), entry);
        if (new FileInfo(file).Length == 0)
        {
            // stored with no data: deflate would write nothing at all, which unzip rejects as a broken stream
            entry.Flags = Utf8Names;
            WriteLocalHeader(zip, entry);
            entries.Add(entry);
            return;
        }
        entry.Method = 8;
        entry.Flags = Utf8Names | SizesAfterData;
        WriteLocalHeader(zip, entry);

        long start = zip.Position;
        uint crc = 0xFFFFFFFF;
        long size = 0;
        var buffer = new byte[1 << 16];
        using (var input = File.OpenRead(file))
        using (var deflate = new DeflateStream(zip, CompressionLevel.Optimal, true))
        {
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                crc = Crc32(crc, buffer, read);
                size += read;
                deflate.Write(buffer, 0, read);
            }
        }
        entry.Crc = ~crc;
        entry.Size = Fits(size, name);
        entry.CompressedSize = Fits(zip.Position - start, name);

        // the data descriptor, since the sizes and the CRC are known only now
        var w = new BinaryWriter(zip, Encoding.UTF8, true);
        w.Write(0x08074b50u);
        w.Write(entry.Crc);
        w.Write(entry.CompressedSize);
        w.Write(entry.Size);
        w.Flush();
        entries.Add(entry);
    }

    private static void WriteLocalHeader(FileStream zip, Entry entry)
    {
        byte[] name = Encoding.UTF8.GetBytes(entry.Name);
        var w = new BinaryWriter(zip, Encoding.UTF8, true);
        w.Write(0x04034b50u);
        w.Write(VersionNeeded);
        w.Write(entry.Flags);
        w.Write(entry.Method);
        w.Write(entry.DosTime);
        w.Write(entry.DosDate);
        w.Write(0u); // CRC, compressed size and size: in the data descriptor, or none for a folder or an empty file
        w.Write(0u);
        w.Write(0u);
        w.Write((ushort)name.Length);
        w.Write((ushort)0);
        w.Write(name);
        w.Flush();
    }

    private static void WriteCentralDirectory(FileStream zip, List<Entry> entries)
    {
        uint start = Offset(zip);
        var w = new BinaryWriter(zip, Encoding.UTF8, true);
        foreach (Entry entry in entries)
        {
            byte[] name = Encoding.UTF8.GetBytes(entry.Name);
            w.Write(0x02014b50u);
            w.Write(MadeByUnix);
            w.Write(VersionNeeded);
            w.Write(entry.Flags);
            w.Write(entry.Method);
            w.Write(entry.DosTime);
            w.Write(entry.DosDate);
            w.Write(entry.Crc);
            w.Write(entry.CompressedSize);
            w.Write(entry.Size);
            w.Write((ushort)name.Length);
            w.Write((ushort)0); // extra
            w.Write((ushort)0); // comment
            w.Write((ushort)0); // disk
            w.Write((ushort)0); // internal attributes
            w.Write(entry.Mode << 16 | (entry.IsDirectory ? 0x10u : 0u)); // Unix mode, and the DOS folder bit
            w.Write(entry.Offset);
            w.Write(name);
        }
        w.Flush();
        uint size = Offset(zip) - start;
        if (entries.Count > 0xFFFF)
        {
            throw new IOException("More than 65535 entries: a zip64 would be needed.");
        }
        w.Write(0x06054b50u);
        w.Write((ushort)0);
        w.Write((ushort)0);
        w.Write((ushort)entries.Count);
        w.Write((ushort)entries.Count);
        w.Write(size);
        w.Write(start);
        w.Write((ushort)0);
        w.Flush();
    }

    private static uint Offset(FileStream zip)
    {
        return Fits(zip.Position, "the zip");
    }

    private static uint Fits(long value, string what)
    {
        if (value > uint.MaxValue)
        {
            throw new IOException(what + " goes past 4 GB: a zip64 would be needed.");
        }
        return (uint)value;
    }

    private static void DosTime(DateTime time, Entry entry)
    {
        if (time.Year < 1980)
        {
            time = new DateTime(1980, 1, 1);
        }
        entry.DosTime = (ushort)(time.Hour << 11 | time.Minute << 5 | time.Second / 2);
        entry.DosDate = (ushort)((time.Year - 1980) << 9 | time.Month << 5 | time.Day);
    }

    private static uint[] crcTable;

    private static uint Crc32(uint crc, byte[] data, int count)
    {
        if (crcTable == null)
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                }
                table[n] = c;
            }
            crcTable = table;
        }
        for (int i = 0; i < count; i++)
        {
            crc = crcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        }
        return crc;
    }
}
