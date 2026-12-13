using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KulasFFXIScytheAnimations;

/// <summary>
/// Minimal reader/patcher for FFXIV .pap animation containers.
///
/// Layout used here (matches how VFXEditor reads the header):
///   0x00 int32  magic "pap "
///   0x04 int32  version
///   0x08 int16  animation count
///   0x0A int16  model id
///   0x0C byte   skeleton type
///   0x0D byte   variant
///   0x0E int32  offset of the animation info table
///   0x12 int32  offset of the Havok data
///   0x16 int32  offset of the footer (timelines)
///
/// Each info table entry is expected to be 0x28 bytes:
///   0x00 char[32] name (null padded)
///   0x20 int16    type
///   0x22 int16    havok index  (which Havok animation this entry plays)
///   0x24 byte     face animation flag
///   0x25..0x27    padding
///
/// The patch only rewrites havok index fields, so no animation data is
/// converted or re-encoded. Everything is validated before writing, and the
/// patcher refuses to touch a file that does not look like this layout.
/// </summary>
public static class PapPatcher
{
    private const uint Magic = 0x20706170; // "pap " little-endian
    private const int HeaderSize = 0x1A;
    private const int EntrySize = 0x28;
    private const int NameLength = 0x20;
    private const int TypeOffset = 0x20;
    private const int HavokIndexOffset = 0x22;

    public sealed record PapEntry(int Slot, string Name, short Type, short HavokIndex, int EntryOffset);

    public static List<PapEntry> ReadEntries(byte[] data)
    {
        if (data.Length < HeaderSize)
            throw new InvalidDataException("File is smaller than a .pap header.");

        if (BitConverter.ToUInt32(data, 0x00) != Magic)
            throw new InvalidDataException("Missing 'pap ' magic.");

        var count = BitConverter.ToInt16(data, 0x08);
        var infoOffset = BitConverter.ToInt32(data, 0x0E);
        var havokOffset = BitConverter.ToInt32(data, 0x12);

        if (count <= 0 || count > 512)
            throw new InvalidDataException($"Implausible animation count {count}.");

        if (infoOffset < HeaderSize || havokOffset > data.Length)
            throw new InvalidDataException("Header offsets are out of range.");

        if (havokOffset < infoOffset + count * EntrySize)
            throw new InvalidDataException(
                $"Info table is smaller than expected ({havokOffset - infoOffset} bytes for {count} entries of {EntrySize}).");

        var entries = new List<PapEntry>(count);
        for (var i = 0; i < count; i++)
        {
            var offset = infoOffset + i * EntrySize;
            var name = ReadName(data, offset);
            var type = BitConverter.ToInt16(data, offset + TypeOffset);
            var havokIndex = BitConverter.ToInt16(data, offset + HavokIndexOffset);

            if (name.Length == 0 || !IsPlausibleName(name))
                throw new InvalidDataException($"Entry {i} has an unreadable name; layout does not match.");

            if (havokIndex < 0 || havokIndex >= count)
                throw new InvalidDataException($"Entry '{name}' has havok index {havokIndex}, outside 0..{count - 1}.");

            entries.Add(new PapEntry(i, name, type, havokIndex, offset));
        }

        return entries;
    }

    /// <summary>
    /// Returns a patched copy of <paramref name="original"/> in which every entry named in
    /// <paramref name="targets"/> plays the same Havok animation as <paramref name="source"/>.
    /// </summary>
    public static byte[] RemapToSource(byte[] original, string source, IReadOnlyCollection<string> targets,
        out List<string> remapped)
    {
        var entries = ReadEntries(original);
        var sourceEntry = entries.Find(e => e.Name == source)
            ?? throw new InvalidDataException($"Source animation '{source}' not found.");

        var patched = (byte[])original.Clone();
        remapped = new List<string>();

        foreach (var target in targets)
        {
            var entry = entries.Find(e => e.Name == target);
            if (entry is null)
                continue; // Not every weapon has every entry; skip quietly.

            BitConverter.GetBytes(sourceEntry.HavokIndex).CopyTo(patched, entry.EntryOffset + HavokIndexOffset);
            remapped.Add(target);
        }

        if (remapped.Count == 0)
            throw new InvalidDataException("None of the target animations exist in this file.");

        // Re-read to make sure the result still parses.
        ReadEntries(patched);
        return patched;
    }

    private static string ReadName(byte[] data, int offset)
    {
        var end = offset;
        var limit = offset + NameLength;
        while (end < limit && data[end] != 0)
            end++;
        return Encoding.ASCII.GetString(data, offset, end - offset);
    }

    private static bool IsPlausibleName(string name)
    {
        foreach (var c in name)
        {
            if (c < 0x20 || c > 0x7E)
                return false;
        }
        return true;
    }
}
