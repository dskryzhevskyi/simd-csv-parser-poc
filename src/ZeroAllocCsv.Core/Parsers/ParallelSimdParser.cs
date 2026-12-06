using System.Runtime.InteropServices;
using ZeroAllocCsv.Core.Internal;
using ZeroAllocCsv.Core.Models;

namespace ZeroAllocCsv.Core.Parsers;

public static class ParallelSimdParser
{
    public static (int Start, int End)[] BuildLineAlignedChunks(byte[] data, int actualLength, int workerCount)
    {
        var start = 0;
        while (start < actualLength && data[start] != (byte)'\n')
        {
            start++;
        }
        start++;

        if (start >= actualLength)
        {
            var emptyChunks = new (int Start, int End)[workerCount];
            for (var i = 0; i < workerCount; i++)
            {
                emptyChunks[i] = (actualLength, actualLength);
            }
            return emptyChunks;
        }

        var payloadLength = actualLength - start;
        var approxChunkSize = payloadLength / workerCount;

        var chunks = new (int Start, int End)[workerCount];
        var currentStart = start;

        for (var i = 0; i < workerCount; i++)
        {
            if (i == workerCount - 1)
            {
                chunks[i] = (currentStart, actualLength);
                break;
            }

            var targetEnd = currentStart + approxChunkSize;
            if (targetEnd >= actualLength)
            {
                chunks[i] = (currentStart, actualLength);
                currentStart = actualLength;
                continue;
            }

            while (targetEnd < actualLength && data[targetEnd] != (byte)'\n')
            {
                targetEnd++;
            }

            var nextStart = targetEnd < actualLength ? targetEnd + 1 : actualLength;
            chunks[i] = (currentStart, nextStart);
            currentStart = nextStart;
        }

        return chunks;
    }

    public static AggregationResult ParseAndAggregate(
        byte[] paddedBuffer,
        (int Start, int End)[] chunks,
        PartRecordStruct[][] chunkBuffers,
        PaddedChunkResult[] chunkResults,
        Task[] workerTasks)
    {
        var workerCount = chunks.Length;

        for (var i = 0; i < workerCount; i++)
        {
            var chunkIdx = i;
            workerTasks[i] = Task.Run(() =>
            {
                var (start, end) = chunks[chunkIdx];
                if (start >= end)
                {
                    chunkResults[chunkIdx] = default;
                    return;
                }

                ref var basePtr = ref MemoryMarshal.GetArrayDataReference(paddedBuffer);
                ref var destBase = ref MemoryMarshal.GetArrayDataReference(chunkBuffers[chunkIdx]);
                ref var brandTableBase = ref MemoryMarshal.GetArrayDataReference(BrandTable.Table);

                var written = SimdBranchlessParser.ParseRange(
                    ref basePtr,
                    start,
                    end,
                    ref destBase,
                    ref brandTableBase,
                    out var localCount,
                    out var localSum);

                ref var res = ref chunkResults[chunkIdx];
                res.Count = localCount;
                res.TotalValueCents = localSum;
                res.RecordCount = written;
            });
        }

        Task.WaitAll(workerTasks);

        var totalCount = 0;
        var grandTotalCents = 0L;
        for (var i = 0; i < workerCount; i++)
        {
            totalCount += chunkResults[i].Count;
            grandTotalCents += chunkResults[i].TotalValueCents;
        }

        return new AggregationResult(totalCount, grandTotalCents);
    }
}
