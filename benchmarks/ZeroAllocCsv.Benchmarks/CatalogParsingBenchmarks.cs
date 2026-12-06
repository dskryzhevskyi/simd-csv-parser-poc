using BenchmarkDotNet.Attributes;
using ZeroAllocCsv.Core.DataGenerator;
using ZeroAllocCsv.Core.Models;
using ZeroAllocCsv.Core.Parsers;

namespace ZeroAllocCsv.Benchmarks;

[MemoryDiagnoser]
[DisassemblyDiagnoser(maxDepth: 2, printSource: true)]
public class CatalogParsingBenchmarks
{
    private byte[] _paddedFileBytes = null!;
    private int _actualFileLength;
    private PartRecordStruct[] _preallocatedStructs = null!;
    private PartRecordStruct[][] _chunkBuffers = null!;
    private PaddedChunkResult[] _chunkResults = null!;
    private (int Start, int End)[] _chunks = null!;
    private Task[] _workerTasks = null!;

    [GlobalSetup]
    public void Setup()
    {
        var tempCsvPath = Path.Combine(
            Path.GetTempPath(),
            "ZeroAllocCsv",
            $"catalog_{CatalogCsvGenerator.DefaultRowCount}_seed{CatalogCsvGenerator.DefaultSeed}.csv");

        if (!File.Exists(tempCsvPath))
        {
            CatalogCsvGenerator.GenerateToFile(tempCsvPath);
        }

        var fileBytes = File.ReadAllBytes(tempCsvPath);
        _actualFileLength = fileBytes.Length;

        _paddedFileBytes = new byte[_actualFileLength + SimdBranchlessParser.OverReadGuardBytes];
        fileBytes.CopyTo(_paddedFileBytes, 0);

        _preallocatedStructs = new PartRecordStruct[CatalogCsvGenerator.DefaultRowCount];

        var workerCount = Environment.ProcessorCount;
        _chunkResults = new PaddedChunkResult[workerCount];
        _chunks = ParallelSimdParser.BuildLineAlignedChunks(_paddedFileBytes, _actualFileLength, workerCount);
        _chunkBuffers = new PartRecordStruct[workerCount][];
        _workerTasks = new Task[workerCount];

        for (var i = 0; i < workerCount; i++)
        {
            var chunkBytes = _chunks[i].End - _chunks[i].Start;
            _chunkBuffers[i] = new PartRecordStruct[(chunkBytes / 20) + 16];
        }
    }

    [Benchmark(Baseline = true)]
    public AggregationResult V0_Baseline_StringSplit_Linq() =>
        BaselineLinqParser.ParseAndAggregate(_paddedFileBytes, _actualFileLength);

    [Benchmark]
    public AggregationResult V1_ZeroAlloc_Span_Utf8Parser() =>
        SpanUtf8Parser.ParseAndAggregate(
            _paddedFileBytes.AsSpan(0, _actualFileLength),
            _preallocatedStructs);

    [Benchmark]
    public AggregationResult V2_Unsafe_Swar_DirectMemory() =>
        SwarDirectParser.ParseAndAggregate(
            _paddedFileBytes,
            _actualFileLength,
            _preallocatedStructs);

    [Benchmark]
    public AggregationResult V3_Simd_PerfectHash_Branchless() =>
        SimdBranchlessParser.ParseAndAggregate(
            _paddedFileBytes,
            _actualFileLength,
            _preallocatedStructs);

    [Benchmark]
    public AggregationResult V4_Parallel_CacheAligned_Simd() =>
        ParallelSimdParser.ParseAndAggregate(
            _paddedFileBytes,
            _chunks,
            _chunkBuffers,
            _chunkResults,
            _workerTasks);
}
