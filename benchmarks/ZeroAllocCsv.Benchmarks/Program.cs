using BenchmarkDotNet.Running;
using ZeroAllocCsv.Benchmarks;

var bench = new CatalogParsingBenchmarks();
bench.Setup();

var r0 = bench.V0_Baseline_StringSplit_Linq();
var r1 = bench.V1_ZeroAlloc_Span_Utf8Parser();
var r2 = bench.V2_Unsafe_Swar_DirectMemory();
var r3 = bench.V3_Simd_PerfectHash_Branchless();
var r4 = bench.V4_Parallel_CacheAligned_Simd();

if (r0 != r1 || r0 != r2 || r0 != r3 || r0 != r4)
{
    throw new InvalidOperationException(
        $"Differential check failed: V0={r0}, V1={r1}, V2={r2}, V3={r3}, V4={r4}");
}

Console.WriteLine($"Differential check passed: {r4.Count:N0} items, total value = {r4.TotalValueCents / 100m:N2}");
Console.WriteLine($"Logical CPU cores: {Environment.ProcessorCount}");
Console.WriteLine("Starting BenchmarkDotNet...\n");

BenchmarkRunner.Run<CatalogParsingBenchmarks>();
