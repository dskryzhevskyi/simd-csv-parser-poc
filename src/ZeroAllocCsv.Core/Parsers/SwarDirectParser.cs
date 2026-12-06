using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ZeroAllocCsv.Core.Internal;
using ZeroAllocCsv.Core.Models;

namespace ZeroAllocCsv.Core.Parsers;

public static class SwarDirectParser
{
    public static AggregationResult ParseAndAggregate(
        byte[] rawBytes,
        int actualLength,
        PartRecordStruct[] destination)
    {
        ref var basePtr = ref MemoryMarshal.GetArrayDataReference(rawBytes);

        var pos = 0;
        while (pos < actualLength && Unsafe.Add(ref basePtr, pos) != (byte)'\n')
        {
            pos++;
        }
        pos++;

        if (pos >= actualLength)
        {
            return default;
        }

        ref var destBase = ref MemoryMarshal.GetArrayDataReference(destination);
        ParseRange(ref basePtr, pos, actualLength, ref destBase, out var count, out var totalCents);

        return new AggregationResult(count, totalCents);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int ParseRange(
        ref byte basePtr,
        int startPos,
        int endPos,
        ref PartRecordStruct destBase,
        out int matchCount,
        out long matchTotalCents)
    {
        var pos = startPos;
        var recordIndex = 0;
        var count = 0;
        var totalCents = 0L;

        while (pos < endPos)
        {
            ref var rec = ref Unsafe.Add(ref destBase, recordIndex++);

            var partId = 0;
            byte b;
            while ((b = Unsafe.Add(ref basePtr, pos++)) != (byte)';')
            {
                partId = partId * 10 + (b - (byte)'0');
            }
            rec.PartId = partId;

            var brandPrefix = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref basePtr, pos));
            var brandId = MapBrandSwar(brandPrefix, ref basePtr, ref pos);
            rec.BrandId = brandId;

            var skuStart = pos;
            while (Unsafe.Add(ref basePtr, pos) != (byte)';')
            {
                pos++;
            }

            var skuLen = pos - skuStart;
            if ((uint)skuLen > 16)
            {
                ThrowSkuTooLong(skuLen);
            }

            rec.SkuLength = (byte)skuLen;
            Unsafe.CopyBlockUnaligned(
                ref Unsafe.As<SkuBuffer16, byte>(ref rec.Sku),
                ref Unsafe.Add(ref basePtr, skuStart),
                (uint)skuLen);
            pos++;

            var whole = 0L;
            while ((b = Unsafe.Add(ref basePtr, pos++)) != (byte)'.')
            {
                whole = whole * 10 + (b - (byte)'0');
            }
            var d1 = Unsafe.Add(ref basePtr, pos) - (byte)'0';
            var d2 = Unsafe.Add(ref basePtr, pos + 1) - (byte)'0';
            var priceCents = whole * 100 + d1 * 10 + d2;
            rec.PriceCents = priceCents;
            pos += 3;

            var stock = 0;
            while ((b = Unsafe.Add(ref basePtr, pos++)) != (byte)';')
            {
                stock = stock * 10 + (b - (byte)'0');
            }
            rec.Stock = stock;

            var weight = 0;
            while (pos < endPos && (b = Unsafe.Add(ref basePtr, pos++)) != (byte)'\n')
            {
                weight = weight * 10 + (b - (byte)'0');
            }
            rec.WeightGrams = weight;

            if (brandId == 1 && stock > 0)
            {
                count++;
                totalCents += priceCents * stock;
            }
        }

        matchCount = count;
        matchTotalCents = totalCents;
        return recordIndex;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte MapBrandSwar(uint prefix4, ref byte basePtr, ref int pos)
    {
        if (prefix4 == BrandTable.KeyBosch) { pos += 6; return 1; }
        if (prefix4 == BrandTable.KeyTrw)   { pos += 4; return 2; }
        if (prefix4 == BrandTable.KeyAte)   { pos += 4; return 3; }
        if (prefix4 == BrandTable.KeySachs) { pos += 6; return 4; }
        if (prefix4 == BrandTable.KeyMann)  { pos += 5; return 5; }
        if (prefix4 == BrandTable.KeyValeo) { pos += 6; return 6; }
        if (prefix4 == BrandTable.KeyDenso) { pos += 6; return 7; }
        if (prefix4 == BrandTable.KeyNgk)   { pos += 4; return 8; }
        if (prefix4 == BrandTable.KeyMahle) { pos += 6; return 9; }
        if (prefix4 == BrandTable.KeyLemf)  { pos += 10; return 10; }
        if (prefix4 == BrandTable.KeyBils)  { pos += 9; return 11; }
        if (prefix4 == BrandTable.KeySkf)   { pos += 4; return 12; }

        while (Unsafe.Add(ref basePtr, pos++) != (byte)';') { }
        return 0;
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowSkuTooLong(int length) =>
        throw new InvalidDataException($"SKU length ({length}) exceeds the 16-byte buffer limit.");
}
