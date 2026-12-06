using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using ZeroAllocCsv.Core.Internal;
using ZeroAllocCsv.Core.Models;

namespace ZeroAllocCsv.Core.Parsers;

public static class SimdBranchlessParser
{
    // Guard bytes past actualLength keep 16-byte Vector128 loads in bounds near EOF.
    public const int OverReadGuardBytes = 32;

    public static AggregationResult ParseAndAggregate(
        byte[] paddedBuffer,
        int actualLength,
        PartRecordStruct[] destination)
    {
        if (paddedBuffer.Length < actualLength + OverReadGuardBytes)
        {
            throw new ArgumentException(
                $"Buffer must include at least {OverReadGuardBytes} guard bytes past actualLength.",
                nameof(paddedBuffer));
        }

        ref var basePtr = ref MemoryMarshal.GetArrayDataReference(paddedBuffer);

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
        ref var brandTableBase = ref MemoryMarshal.GetArrayDataReference(BrandTable.Table);

        ParseRange(ref basePtr, pos, actualLength, ref destBase, ref brandTableBase, out var count, out var totalCents);

        return new AggregationResult(count, totalCents);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int ParseRange(
        ref byte basePtr,
        int startPos,
        int endPos,
        ref PartRecordStruct destBase,
        ref BrandLookupEntry brandTableBase,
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
            var slot = (brandPrefix * BrandTable.HashMultiplier) >> BrandTable.HashShift;
            var entry = Unsafe.Add(ref brandTableBase, (nint)slot);

            byte brandId;
            if (entry.ExpectedPrefix == brandPrefix)
            {
                brandId = entry.BrandId;
                pos += entry.Advance;
            }
            else
            {
                brandId = 0;
                while (Unsafe.Add(ref basePtr, pos++) != (byte)';') { }
            }
            rec.BrandId = brandId;

            var skuStart = pos;
            var raw16 = Vector128.LoadUnsafe(ref basePtr, (nuint)skuStart);
            Unsafe.WriteUnaligned(ref Unsafe.As<SkuBuffer16, byte>(ref rec.Sku), raw16);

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

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowSkuTooLong(int length) =>
        throw new InvalidDataException($"SKU length ({length}) exceeds the 16-byte buffer limit.");
}
