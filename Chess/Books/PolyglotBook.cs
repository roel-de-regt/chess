using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;

namespace Chess.Books;

/// <summary>Reads a sorted Polyglot file. Keep the file immutable until disposal.</summary>
public sealed class PolyglotBook : IDisposable
{
    public readonly record struct Entry(ulong Key, ushort Move, ushort Weight, uint Learn);

    private const int Size = 16;
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly long _count;

    public PolyglotBook(string path)
    {
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var length = stream.Length;
        if (length == 0 || length % Size != 0)
            throw new InvalidDataException("Expected a non-empty sequence of 16-byte Polyglot entries.");

        _count = length / Size;
        _file = MemoryMappedFile.CreateFromFile(stream, null, 0, MemoryMappedFileAccess.Read,
            HandleInheritability.None, leaveOpen: true);
        try
        {
            _view = _file.CreateViewAccessor(0, length, MemoryMappedFileAccess.Read);
        }
        catch
        {
            _file.Dispose();
            throw;
        }
    }

    private ulong KeyAt(long index)
    {
        var key = _view.ReadUInt64(index * Size);
        return BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(key) : key;
    }

    public IEnumerable<Entry> Find(ulong key)
    {
        long low = 0, high = _count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (KeyAt(mid) < key)
                low = mid + 1;
            else
                high = mid;
        }

        for (var i = low; i < _count && KeyAt(i) == key; i++)
        {
            var offset = i * Size;
            var move = _view.ReadUInt16(offset + 8);
            var weight = _view.ReadUInt16(offset + 10);
            var learn = _view.ReadUInt32(offset + 12);
            yield return BitConverter.IsLittleEndian
                ? new Entry(key, BinaryPrimitives.ReverseEndianness(move),
                    BinaryPrimitives.ReverseEndianness(weight), BinaryPrimitives.ReverseEndianness(learn))
                : new Entry(key, move, weight, learn);
        }
    }

    public void Dispose()
    {
        _view.Dispose();
        _file.Dispose();
    }
}
