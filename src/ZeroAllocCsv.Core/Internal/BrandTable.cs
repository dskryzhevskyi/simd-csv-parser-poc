using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ZeroAllocCsv.Core.Models;

namespace ZeroAllocCsv.Core.Internal;

internal static class BrandTable
{
    internal static readonly uint KeyBosch = Read4("BOSC"u8);
    internal static readonly uint KeyTrw   = Read4("TRW;"u8);
    internal static readonly uint KeyAte   = Read4("ATE;"u8);
    internal static readonly uint KeySachs = Read4("SACH"u8);
    internal static readonly uint KeyMann  = Read4("MANN"u8);
    internal static readonly uint KeyValeo = Read4("VALE"u8);
    internal static readonly uint KeyDenso = Read4("DENS"u8);
    internal static readonly uint KeyNgk   = Read4("NGK;"u8);
    internal static readonly uint KeyMahle = Read4("MAHL"u8);
    internal static readonly uint KeyLemf  = Read4("LEMF"u8);
    internal static readonly uint KeyBils  = Read4("BILS"u8);
    internal static readonly uint KeySkf   = Read4("SKF;"u8);

    // Maps the 12 brand prefixes to unique slots in [0..31] (256 bytes total, fits in L1).
    internal const uint HashMultiplier = 0x1E35A7BDu;
    internal const int HashShift = 27;

    internal static readonly BrandLookupEntry[] Table = BuildLookupTable();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Read4(ReadOnlySpan<byte> s) =>
        Unsafe.ReadUnaligned<uint>(ref MemoryMarshal.GetReference(s));

    private static BrandLookupEntry[] BuildLookupTable()
    {
        var table = new BrandLookupEntry[32];
        ReadOnlySpan<(uint Prefix, byte Id, byte Advance)> items =
        [
            (KeyBosch, 1, 6),
            (KeyTrw,   2, 4),
            (KeyAte,   3, 4),
            (KeySachs, 4, 6),
            (KeyMann,  5, 5),
            (KeyValeo, 6, 6),
            (KeyDenso, 7, 6),
            (KeyNgk,   8, 4),
            (KeyMahle, 9, 6),
            (KeyLemf,  10, 10),
            (KeyBils,  11, 9),
            (KeySkf,   12, 4)
        ];

        foreach (var item in items)
        {
            var slot = (item.Prefix * HashMultiplier) >> HashShift;
            if (table[slot].BrandId != 0)
            {
                throw new InvalidOperationException($"Hash collision at slot {slot}.");
            }

            table[slot] = new BrandLookupEntry(item.Prefix, item.Id, item.Advance);
        }

        return table;
    }
}
