using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

/// <summary>
/// EBBR 1.2 exists in more than one arrangement: the same game with its pieces in another order, which a rebuilt patch
/// gives. The port is made from the one of July 2026. This puts a player's own file back into that order, in memory,
/// by following the game's own addresses from piece to piece, and accepts the result only if it is that game to the last bit.
/// The list it works from, ebbr-1.2.layout, holds addresses, lengths and checksums, and nothing of the game itself.
/// </summary>
public static class EbbrLayout
{
    /// <param name="Rom">The game in the July order, or null.</param>
    /// <param name="Resembles">It is not that game, but most of its pieces are there: EBBR with something really changed.</param>
    public sealed record Result(byte[]? Rom, bool Resembles);

    // How an address is stored: three bytes; two and its bank five further on; two and its bank two before; two in the same
    // bank; a sound sample's place in its pack; a plain number (two bytes, one byte); two bytes in bank CC.
    private enum Kind : byte { Far, Split, BankFirst, Near, Sample, Word, Byte, Effect }
    private readonly record struct Field(int At, Kind Kind, int Value);
    private readonly record struct Piece(int Start, int Length, uint Crc);
    private sealed record Pack(int Table, int Count, int Data, int Base, (int Start, int End, uint Crc)[] Samples);
    private sealed record Recipe(int Size, byte[] Sha256, Field[] Fields, Piece[] Pieces, (int Start, int Length)[] Zeros, Pack[] Packs, bool[] IsAddress);

    private static readonly Lazy<Recipe> Known = new(Read);
    private const int Cartridge = 0xC00000, SearchFrom = 0x331000, SearchTo = 0x3F0000, MostToSearch = 40, LongestToSearch = 512;

    public static Result Restore(ReadOnlySpan<byte> rom)
    {
        var recipe = Known.Value;
        if (rom.Length != recipe.Size) return new(null, false);
        var file = rom.ToArray();
        var from = new int[file.Length];        // for every byte of the July order, where it is in this file
        for (var i = 0; i < from.Length; i++) from[i] = i;
        foreach (var piece in recipe.Pieces) Array.Fill(from, -1, piece.Start, piece.Length);
        foreach (var (start, length) in recipe.Zeros) Array.Fill(from, -1, start, length);

        var pieces = recipe.Pieces;
        var at = new Dictionary<int, int>(pieces.Length);
        for (var i = 0; i < pieces.Length; i++) at[pieces[i].Start] = i;
        var place = new int[pieces.Length];
        Array.Fill(place, -1);
        var found = 0;
        var work = new Queue<(int Start, int End)>();

        bool Fits(int index, int start)
        {
            var piece = pieces[index];
            if (start < 0 || start > file.Length - piece.Length) return false;
            var crc = uint.MaxValue;
            for (var i = 0; i < piece.Length; i++)
                if (!recipe.IsAddress[piece.Start + i]) crc = Table[(crc ^ file[start + i]) & 255] ^ (crc >> 8);
            return ~crc == piece.Crc;
        }
        void Place(int index, int start)
        {
            var piece = pieces[index];
            place[index] = start;
            found++;
            for (var i = 0; i < piece.Length; i++) from[piece.Start + i] = start + i;
            work.Enqueue((piece.Start, piece.Start + piece.Length));
        }
        void Follow(Field field)
        {
            var target = field.Kind switch
            {
                Kind.Far or Kind.Split or Kind.BankFirst => field.Value - Cartridge,
                Kind.Near => field.At & 0xFF0000 | field.Value,
                Kind.Effect => 0x0C0000 | field.Value,
                _ => -1,
            };
            if (target < 0 || !at.TryGetValue(target, out var index) || place[index] >= 0) return;
            var here = from[field.At];
            if (here < 2 || here + 5 >= file.Length) return;
            var start = Word(file, here) | field.Kind switch
            {
                Kind.Far => file[here + 2] - 0xC0 << 16,
                Kind.Split => file[here + 5] - 0xC0 << 16,
                Kind.BankFirst => file[here - 2] - 0xC0 << 16,
                Kind.Effect => 0x0C0000,
                _ => here & 0xFF0000,
            };
            if (Fits(index, start)) Place(index, start);
        }
        void FollowAll()
        {
            while (work.TryDequeue(out var part))
                for (var i = FirstField(recipe.Fields, part.Start); i < recipe.Fields.Length && recipe.Fields[i].At < part.End; i++) Follow(recipe.Fields[i]);
        }

        foreach (var field in recipe.Fields) if (from[field.At] >= 0) Follow(field);
        FollowAll();
        // What no address names lies beside a piece that was found...
        for (var before = -1; before != found;)
        {
            before = found;
            for (var i = 0; i < pieces.Length; i++)
            {
                if (place[i] >= 0) continue;
                foreach (var other in new[] { i - 1, i + 1 })
                {
                    if (other < 0 || other >= pieces.Length || place[other] < 0) continue;
                    var start = place[other] + pieces[i].Start - pieces[other].Start;
                    if (!Fits(i, start)) continue;
                    Place(i, start);
                    break;
                }
            }
            FollowAll();
        }
        // ...and the last few are looked for.
        var resembles = found > pieces.Length * 9 / 10;
        if (pieces.Length - found > MostToSearch) return new(null, resembles);
        for (var i = 0; i < pieces.Length; i++)
        {
            if (place[i] >= 0) continue;
            if (pieces[i].Length > LongestToSearch) return new(null, resembles);
            for (var start = SearchFrom; start < SearchTo && place[i] < 0; start++) if (Fits(i, start)) Place(i, start);
            if (place[i] < 0) return new(null, resembles);
            FollowAll();
        }

        var result = new byte[file.Length];
        for (var i = 0; i < result.Length; i++) if (from[i] >= 0) result[i] = file[from[i]];
        var values = recipe.Fields.Where(field => field.Kind == Kind.Sample).ToDictionary(field => field.At, field => field.Value);
        foreach (var pack in recipe.Packs)
        {
            var origin = Word(file, pack.Data - 2);
            foreach (var (start, end, crc) in pack.Samples)
            {
                var entry = Enumerable.Range(0, pack.Count).Select(i => pack.Table + 4 + 4 * i).First(entry => values[entry] - pack.Base == start);
                var source = pack.Data + Word(file, entry) - origin;
                if (source < 0 || source > file.Length - (end - start) || Crc(file.AsSpan(source, end - start)) != crc) return new(null, resembles);
                file.AsSpan(source, end - start).CopyTo(result.AsSpan(pack.Data + start));
            }
        }
        foreach (var field in recipe.Fields)
            for (var i = 0; i < Parts[(int)field.Kind].Length; i++) result[field.At + Parts[(int)field.Kind][i]] = (byte)(field.Value >> 8 * i);
        return SHA256.HashData(result).AsSpan().SequenceEqual(recipe.Sha256) ? new(result, true) : new(null, resembles);
    }

    private static readonly int[][] Parts = { new[] { 0, 1, 2 }, new[] { 0, 1, 5 }, new[] { 0, 1, -2 }, new[] { 0, 1 }, new[] { 0, 1 }, new[] { 0, 1 }, new[] { 0 }, new[] { 0, 1 } };
    private static int Word(byte[] data, int at) => data[at] | data[at + 1] << 8;

    private static int FirstField(Field[] fields, int at)
    {
        int low = 0, high = fields.Length;
        while (low < high) { var middle = low + high >> 1; if (fields[middle].At < at) low = middle + 1; else high = middle; }
        return low;
    }

    private static readonly uint[] Table = Enumerable.Range(0, 256).Select(i =>
    {
        var value = (uint)i;
        for (var bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? value >> 1 ^ 0xEDB88320 : value >> 1;
        return value;
    }).ToArray();
    private static uint Crc(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data) crc = Table[(crc ^ value) & 255] ^ (crc >> 8);
        return ~crc;
    }

    private static Recipe Read()
    {
        using var resource = typeof(EbbrLayout).Assembly.GetManifestResourceStream("ebbr-1.2.layout")!;
        var head = new byte[44];
        resource.ReadExactly(head);
        using var unpacked = new MemoryStream();
        using (var deflate = new DeflateStream(resource, CompressionMode.Decompress)) deflate.CopyTo(unpacked);
        var data = unpacked.ToArray();
        var next = 0;
        int Number() { int value = 0, shift = 0; while (true) { var part = data[next++]; value |= (part & 127) << shift; shift += 7; if (part < 128) return value; } }
        int Bytes(int count) { var value = 0; for (var i = 0; i < count; i++) value |= data[next++] << 8 * i; return value; }

        var size = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8));
        var address = new bool[size];
        var fields = new Field[Number()];
        for (int i = 0, last = 0; i < fields.Length; i++)
        {
            last += Number();
            var kind = (Kind)Bytes(1);
            fields[i] = new(last, kind, Bytes(kind <= Kind.BankFirst ? 3 : kind == Kind.Byte ? 1 : 2));
            foreach (var part in Parts[(int)kind]) address[last + part] = true;
        }
        var pieces = new Piece[Number()];
        for (int i = 0, last = 0; i < pieces.Length; i++) { last += Number(); pieces[i] = new(last, Number(), (uint)Bytes(4)); }
        var zeros = new (int, int)[Number()];
        for (int i = 0, last = 0; i < zeros.Length; i++) { last += Number(); zeros[i] = (last, Number()); }
        var values = fields.ToDictionary(field => field.At, field => field.Value);
        var packs = new Pack[Number()];
        for (var i = 0; i < packs.Length; i++)
        {
            int table = Number(), count = Number(), start = Number(), origin = Bytes(2), length = Number();
            var starts = Enumerable.Range(0, count).Select(entry => values[table + 4 + 4 * entry] - origin).Distinct().Order().Append(length).ToArray();
            packs[i] = new(table, count, start, origin, starts.Zip(starts.Skip(1)).Select(range => (range.First, range.Second, (uint)Bytes(4))).ToArray());
        }
        return new(size, head[12..44], fields, pieces, zeros, packs, address);
    }
}
