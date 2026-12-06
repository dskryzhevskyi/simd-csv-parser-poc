using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ZeroAllocCsv.Core.Models;

[InlineArray(16)]
public struct SkuBuffer16
{
    private byte _element0;
}

// 38 bytes total, ordered largest-to-smallest to avoid internal padding under Pack = 1.
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PartRecordStruct
{
    public long PriceCents;
    public int PartId;
    public int Stock;
    public int WeightGrams;
    public SkuBuffer16 Sku;
    public byte BrandId;
    public byte SkuLength;
}
