# High-Throughput Zero-Allocation CSV Parsing in .NET

[![CI](https://github.com/dskryzhevskyi/simd-csv-parser-poc/actions/workflows/ci.yml/badge.svg)](https://github.com/dskryzhevskyi/simd-csv-parser-poc/actions/workflows/ci.yml)
![.NET 11](https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet&logoColor=white)
![SIMD](https://img.shields.io/badge/SIMD-Vector128%20%2F%20SWAR-0EA5E9)
![Zero-Allocation](https://img.shields.io/badge/Allocations-Zero--Alloc%20Hot%20Path-16A34A)
![Benchmarks](https://img.shields.io/badge/Benchmarks-BenchmarkDotNet-D97706)
![License: MIT](https://img.shields.io/badge/License-MIT-0F766E.svg)

A Proof of Concept (POC) built on .NET 11 for fixed-schema CSV parsing, filtering, and aggregation across five stages: from `string.Split` + LINQ to zero-allocation `Span<byte>`, SWAR, 128-bit SIMD with a branchless perfect hash table, and cache-line-aligned parallel workers.

---

## Benchmark Results

> [!IMPORTANT]
> `V4_Parallel_CacheAligned_Simd` processes 500,000 catalog rows (~17 MB UTF-8) in **4.022 ms** (~94.1x faster than `V0_Baseline_StringSplit_Linq` at **378.456 ms**).

### Execution Time Comparison (Lower is Better)

```mermaid
xychart-beta
    title "500k CSV Parse & Aggregate Time (ms)"
    x-axis ["V0 Baseline", "V1 Span", "V2 SWAR", "V3 SIMD", "V4 Parallel"]
    y-axis "Mean Time (ms)" 0 --> 400
    bar [378.46, 28.75, 17.67, 17.53, 4.02]
```

### Detailed Metrics

| Stage | Method | Mean | Relative Time | Speedup | Code Size | Allocated |
| :--- | :--- | ---: | :--- | ---: | ---: | ---: |
| **V0** | `V0_Baseline_StringSplit_Linq` | `378.456 ms` | `████████████████████` 100.0% | `1.0x` | 5,799 B | 280,074,040 B |
| **V1** | `V1_ZeroAlloc_Span_Utf8Parser` | `28.752 ms` | `██░░░░░░░░░░░░░░░░░░` 7.6% | `13.2x` | 3,527 B | 0 B |
| **V2** | `V2_Unsafe_Swar_DirectMemory` | `17.672 ms` | `█░░░░░░░░░░░░░░░░░░░` 4.7% | `21.4x` | 1,334 B | 0 B |
| **V3** | `V3_Simd_PerfectHash_Branchless` | `17.534 ms` | `█░░░░░░░░░░░░░░░░░░░` 4.6% | `21.6x` | 2,424 B | 0 B |
| **V4** | `V4_Parallel_CacheAligned_Simd` | `4.022 ms` | `▏░░░░░░░░░░░░░░░░░░░` 1.1% | `94.1x` | 6,452 B | 2,152 B |

<details>
<summary><b>Raw BenchmarkDotNet Output & Hardware Environment</b></summary>

```text
BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26300.9974)
12th Gen Intel Core i7-1255U 2.61GHz, 1 CPU, 12 logical and 10 physical cores
Memory: 39.69 GB Total, 25.01 GB Available
.NET SDK 11.0.100
  [Host]     : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

| Method                         | Mean       | Error     | StdDev     | Ratio | Code Size | Gen0       | Gen1       | Gen2      | Allocated   | Alloc Ratio |
|------------------------------- |-----------:|----------:|-----------:|------:|----------:|-----------:|-----------:|----------:|------------:|------------:|
| V0_Baseline_StringSplit_Linq   | 378.456 ms | 7.4170 ms | 13.7478 ms |  1.00 |   5,799 B | 39000.0000 | 16000.0000 | 3000.0000 | 280074040 B |       1.000 |
| V1_ZeroAlloc_Span_Utf8Parser   |  28.752 ms | 0.3942 ms |  0.3687 ms |  0.08 |   3,527 B |          - |          - |         - |           - |       0.000 |
| V2_Unsafe_Swar_DirectMemory    |  17.672 ms | 0.3529 ms |  0.4947 ms |  0.05 |   1,334 B |          - |          - |         - |           - |       0.000 |
| V3_Simd_PerfectHash_Branchless |  17.534 ms | 0.2909 ms |  0.2721 ms |  0.05 |   2,424 B |          - |          - |         - |           - |       0.000 |
| V4_Parallel_CacheAligned_Simd  |   4.022 ms | 0.0778 ms |  0.1011 ms |  0.01 |   6,452 B |          - |          - |         - |      2152 B |       0.000 |
```

</details>

---

## Optimization Stages

| Stage | Method | Techniques | Bottleneck Removed |
| :--- | :--- | :--- | :--- |
| **V0** | `V0_Baseline_StringSplit_Linq` | `Encoding.UTF8.GetString`, `string.Split`, `class` rows, LINQ | Baseline: UTF-16 decode, ~267 MB allocations, GC collections |
| **V1** | `V1_ZeroAlloc_Span_Utf8Parser` | `ReadOnlySpan<byte>`, `Utf8Parser`, 38-byte `PartRecordStruct`, `[InlineArray(16)]` | Managed heap allocations (`0 B`) |
| **V2** | `V2_Unsafe_Swar_DirectMemory` | `Unsafe.Add`, inline integer loops, 32-bit SWAR brand prefixes | `Span.Slice` bounds checks and `SequenceEqual` chains |
| **V3** | `V3_Simd_PerfectHash_Branchless` | 256-byte L1 perfect hash table, `Vector128.LoadUnsafe` (`vmovups`) SKU copy | Brand lookup branches and variable-length `Memmove` calls |
| **V4** | `V4_Parallel_CacheAligned_Simd` | Newline-aligned chunks across cores, 64-byte padded `PaddedChunkResult` | Single-core throughput limit and inter-core false sharing |

---

## Implementation Notes

* `PartRecordStruct` is 38 bytes (`[StructLayout(LayoutKind.Sequential, Pack = 1)]`) with fields ordered by size (`long` price in cents, three `int` fields, `[InlineArray(16)]` SKU buffer, two `byte` fields) to avoid padding waste and heap pointers.
* Brand lookup reads 4 bytes via `Unsafe.ReadUnaligned<uint>` and computes `slot = (prefix * BrandTable.HashMultiplier) >> BrandTable.HashShift` into a 32-slot (256-byte) table in L1 cache with zero collisions.
* SKU copy loads 16 bytes via `Vector128.LoadUnsafe` into `SkuBuffer16`. The input buffer has 32 zero guard bytes past `actualLength` so loads near EOF stay within bounds.
* `PaddedChunkResult` (`[StructLayout(LayoutKind.Explicit, Size = 64)]`) isolates per-worker totals on separate cache lines to prevent false sharing.

---

## Repository Structure

```text
zero-alloc-csv-simd/
├── .github/
│   └── workflows/
│       └── ci.yml
├── benchmarks/
│   └── ZeroAllocCsv.Benchmarks/
│       ├── CatalogParsingBenchmarks.cs
│       └── Program.cs
├── src/
│   └── ZeroAllocCsv.Core/
│       ├── DataGenerator/
│       │   └── CatalogCsvGenerator.cs
│       ├── Internal/
│       │   └── BrandTable.cs
│       ├── Models/
│       │   ├── AggregationResult.cs
│       │   ├── BrandLookupEntry.cs
│       │   ├── PaddedChunkResult.cs
│       │   ├── PartRecordClass.cs
│       │   └── PartRecordStruct.cs
│       └── Parsers/
│           ├── BaselineLinqParser.cs
│           ├── ParallelSimdParser.cs
│           ├── SimdBranchlessParser.cs
│           ├── SpanUtf8Parser.cs
│           └── SwarDirectParser.cs
├── tests/
│   └── ZeroAllocCsv.Tests/
│       └── ParserEquivalenceTests.cs
├── LICENSE
├── README.md
└── ZeroAllocCsv.slnx
```

---

## Running Tests & Benchmarks

Requires .NET 11 SDK.

```bash
dotnet test -c Release
```

```bash
dotnet run --project benchmarks/ZeroAllocCsv.Benchmarks -c Release
```

`CatalogParsingBenchmarks` generates the 500,000-row dataset in the system temp folder on first run, checks that all five implementations return matching results, and runs `BenchmarkDotNet` (`MemoryDiagnoser` and `DisassemblyDiagnoser`).

---

## Scope & Trade-Offs

Fixed-schema POC rather than a general RFC 4180 CSV parser:
* Assumes UTF-8 without BOM, `;` delimiter, no quoted fields with embedded `;` or `\n`, and SKU length up to 16 ASCII bytes (checked with a guard exception).
* Fits internal feeds, catalog syncs, and pricing pipelines where the schema is fixed and low latency or zero GC overhead matters.

---

## License

[MIT License](LICENSE)
