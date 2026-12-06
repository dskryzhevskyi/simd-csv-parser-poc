using System.Runtime.InteropServices;

namespace ZeroAllocCsv.Core.Models;

// 8 bytes per entry so 8 entries fit into a single 64-byte cache line.
[StructLayout(LayoutKind.Sequential, Size = 8)]
public readonly struct BrandLookupEntry(uint expectedPrefix, byte brandId, byte advance)
{
    public readonly uint ExpectedPrefix = expectedPrefix;
    public readonly byte BrandId = brandId;
    public readonly byte Advance = advance;
}
