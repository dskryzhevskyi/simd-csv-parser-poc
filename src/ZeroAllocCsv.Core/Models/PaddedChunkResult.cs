using System.Runtime.InteropServices;

namespace ZeroAllocCsv.Core.Models;

// Padded to 64 bytes (typical cache line) to prevent false sharing across worker threads.
[StructLayout(LayoutKind.Explicit, Size = 64)]
public struct PaddedChunkResult
{
    [FieldOffset(0)] public int Count;
    [FieldOffset(8)] public long TotalValueCents;
    [FieldOffset(16)] public int RecordCount;
}
