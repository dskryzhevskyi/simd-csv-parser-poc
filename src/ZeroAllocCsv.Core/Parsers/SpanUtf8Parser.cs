using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ZeroAllocCsv.Core.Models;

namespace ZeroAllocCsv.Core.Parsers;

public static class SpanUtf8Parser
{
    public static AggregationResult ParseAndAggregate(
        ReadOnlySpan<byte> rawBytes,
        Span<PartRecordStruct> destination)
    {
        var headerEnd = rawBytes.IndexOf((byte)'\n');
        if (headerEnd < 0)
        {
            return default;
        }

        var remaining = rawBytes.Slice(headerEnd + 1);
        var recordIndex = 0;

        while (!remaining.IsEmpty)
        {
            var lineEnd = remaining.IndexOf((byte)'\n');
            ReadOnlySpan<byte> line;

            if (lineEnd >= 0)
            {
                line = remaining.Slice(0, lineEnd);
                remaining = remaining.Slice(lineEnd + 1);
            }
            else
            {
                line = remaining;
                remaining = default;
            }

            if (line.IsEmpty)
            {
                continue;
            }

            ref var rec = ref destination[recordIndex++];

            var sep = line.IndexOf((byte)';');
            Utf8Parser.TryParse(line.Slice(0, sep), out rec.PartId, out _);
            line = line.Slice(sep + 1);

            sep = line.IndexOf((byte)';');
            rec.BrandId = MapBrandToId(line.Slice(0, sep));
            line = line.Slice(sep + 1);

            sep = line.IndexOf((byte)';');
            var skuSpan = line.Slice(0, sep);
            if ((uint)skuSpan.Length > 16)
            {
                ThrowSkuTooLong(skuSpan.Length);
            }

            rec.SkuLength = (byte)skuSpan.Length;
            skuSpan.CopyTo(MemoryMarshal.CreateSpan(ref Unsafe.As<SkuBuffer16, byte>(ref rec.Sku), 16));
            line = line.Slice(sep + 1);

            sep = line.IndexOf((byte)';');
            var dot = line.Slice(0, sep).IndexOf((byte)'.');
            Utf8Parser.TryParse(line.Slice(0, dot), out long whole, out _);
            Utf8Parser.TryParse(line.Slice(dot + 1, sep - dot - 1), out long cents, out _);
            rec.PriceCents = whole * 100 + cents;
            line = line.Slice(sep + 1);

            sep = line.IndexOf((byte)';');
            Utf8Parser.TryParse(line.Slice(0, sep), out rec.Stock, out _);
            line = line.Slice(sep + 1);

            if (!line.IsEmpty)
            {
                Utf8Parser.TryParse(line, out rec.WeightGrams, out _);
            }
            else
            {
                rec.WeightGrams = 0;
            }
        }

        var count = 0;
        var totalCents = 0L;
        for (var i = 0; i < recordIndex; i++)
        {
            ref readonly var rec = ref destination[i];
            if (rec.BrandId == 1 && rec.Stock > 0)
            {
                count++;
                totalCents += rec.PriceCents * rec.Stock;
            }
        }

        return new AggregationResult(count, totalCents);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte MapBrandToId(ReadOnlySpan<byte> brand) => brand.Length switch
    {
        3 when brand.SequenceEqual("TRW"u8) => 2,
        3 when brand.SequenceEqual("ATE"u8) => 3,
        3 when brand.SequenceEqual("NGK"u8) => 8,
        3 when brand.SequenceEqual("SKF"u8) => 12,
        4 when brand.SequenceEqual("MANN"u8) => 5,
        5 when brand.SequenceEqual("BOSCH"u8) => 1,
        5 when brand.SequenceEqual("SACHS"u8) => 4,
        5 when brand.SequenceEqual("VALEO"u8) => 6,
        5 when brand.SequenceEqual("DENSO"u8) => 7,
        5 when brand.SequenceEqual("MAHLE"u8) => 9,
        8 when brand.SequenceEqual("BILSTEIN"u8) => 11,
        9 when brand.SequenceEqual("LEMFORDER"u8) => 10,
        _ => 0
    };

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowSkuTooLong(int length) =>
        throw new InvalidDataException($"SKU length ({length}) exceeds the 16-byte buffer limit.");
}
