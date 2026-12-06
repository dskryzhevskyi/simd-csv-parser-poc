using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;
using ZeroAllocCsv.Core.DataGenerator;
using ZeroAllocCsv.Core.Models;
using ZeroAllocCsv.Core.Parsers;

namespace ZeroAllocCsv.Tests;

public sealed class ParserEquivalenceTests
{
    [Fact]
    public void AllParsers_ProduceIdenticalResults_OnGeneratedDataset()
    {
        const int rowCount = 10_000;
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_catalog_{Guid.NewGuid():N}.csv");

        try
        {
            CatalogCsvGenerator.GenerateToFile(tempFile, rowCount: rowCount, seed: 123);
            var rawBytes = File.ReadAllBytes(tempFile);
            var actualLength = rawBytes.Length;

            var paddedBytes = new byte[actualLength + SimdBranchlessParser.OverReadGuardBytes];
            rawBytes.CopyTo(paddedBytes, 0);

            var dest = new PartRecordStruct[rowCount];

            var r0 = BaselineLinqParser.ParseAndAggregate(paddedBytes, actualLength);
            var r1 = SpanUtf8Parser.ParseAndAggregate(paddedBytes.AsSpan(0, actualLength), dest);
            var r2 = SwarDirectParser.ParseAndAggregate(paddedBytes, actualLength, dest);
            var r3 = SimdBranchlessParser.ParseAndAggregate(paddedBytes, actualLength, dest);

            var workerCount = 4;
            var chunks = ParallelSimdParser.BuildLineAlignedChunks(paddedBytes, actualLength, workerCount);
            var chunkBuffers = new PartRecordStruct[workerCount][];
            for (var i = 0; i < workerCount; i++)
            {
                chunkBuffers[i] = new PartRecordStruct[rowCount];
            }
            var chunkResults = new PaddedChunkResult[workerCount];
            var tasks = new Task[workerCount];

            var r4 = ParallelSimdParser.ParseAndAggregate(
                paddedBytes, chunks, chunkBuffers, chunkResults, tasks);

            Assert.Equal(r0, r1);
            Assert.Equal(r0, r2);
            Assert.Equal(r0, r3);
            Assert.Equal(r0, r4);
            Assert.True(r0.Count > 0);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void Parsers_HandleEdgeCases_EmptyWeight_UnknownBrand_MissingTrailingNewline()
    {
        const string csv =
            "PartId;Brand;Sku;Price;Stock;WeightGrams\n" +
            "1;BOSCH;0986-12345;10.50;2;\n" +
            "2;UNKNOWN;XYZ-999;99.99;10;500\n" +
            "3;BOSCH;0986-54321;25.00;0;1200\n" +
            "4;LEMFORDER;354-111111-A;100.05;3;450\n" +
            "5;BOSCH;13.0460-999999-A;5.25;4;";

        var raw = Encoding.UTF8.GetBytes(csv);
        var padded = new byte[raw.Length + SimdBranchlessParser.OverReadGuardBytes];
        raw.CopyTo(padded, 0);

        var dest = new PartRecordStruct[10];

        var r0 = BaselineLinqParser.ParseAndAggregate(padded, raw.Length);
        var r1 = SpanUtf8Parser.ParseAndAggregate(padded.AsSpan(0, raw.Length), dest);
        var r2 = SwarDirectParser.ParseAndAggregate(padded, raw.Length, dest);
        var r3 = SimdBranchlessParser.ParseAndAggregate(padded, raw.Length, dest);

        var expected = new AggregationResult(2, 4200);

        Assert.Equal(expected, r0);
        Assert.Equal(expected, r1);
        Assert.Equal(expected, r2);
        Assert.Equal(expected, r3);

        ref var lastRecord = ref dest[4];
        Assert.Equal(16, lastRecord.SkuLength);
        var extractedSku = MemoryMarshal.CreateReadOnlySpan(
            ref Unsafe.As<SkuBuffer16, byte>(ref lastRecord.Sku),
            lastRecord.SkuLength);
        Assert.Equal("13.0460-999999-A", Encoding.UTF8.GetString(extractedSku));
    }

    [Fact]
    public void SimdAndSwarParsers_ThrowInvalidDataException_WhenSkuExceeds16Bytes()
    {
        const string csv =
            "PartId;Brand;Sku;Price;Stock;WeightGrams\n" +
            "1;BOSCH;12345678901234567;10.00;1;100\n";

        var raw = Encoding.UTF8.GetBytes(csv);
        var padded = new byte[raw.Length + SimdBranchlessParser.OverReadGuardBytes];
        raw.CopyTo(padded, 0);
        var dest = new PartRecordStruct[2];

        Assert.Throws<InvalidDataException>(() =>
            SpanUtf8Parser.ParseAndAggregate(padded.AsSpan(0, raw.Length), dest));

        Assert.Throws<InvalidDataException>(() =>
            SwarDirectParser.ParseAndAggregate(padded, raw.Length, dest));

        Assert.Throws<InvalidDataException>(() =>
            SimdBranchlessParser.ParseAndAggregate(padded, raw.Length, dest));
    }

    [Fact]
    public void StructLayouts_MatchExpectedCacheLineSizes()
    {
        Assert.Equal(38, Unsafe.SizeOf<PartRecordStruct>());
        Assert.Equal(64, Unsafe.SizeOf<PaddedChunkResult>());
        Assert.Equal(8, Unsafe.SizeOf<BrandLookupEntry>());
    }
}
