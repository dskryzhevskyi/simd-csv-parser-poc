using System.Buffers;
using System.Buffers.Text;

namespace ZeroAllocCsv.Core.DataGenerator;

public static class CatalogCsvGenerator
{
    public const int DefaultRowCount = 500_000;
    public const int DefaultSeed = 42;

    private const int BufferSize = 65_536;
    private const int FlushThreshold = 60_000;

    private static readonly byte[][] BrandsUtf8 =
    [
        "BOSCH"u8.ToArray(), "TRW"u8.ToArray(), "ATE"u8.ToArray(), "SACHS"u8.ToArray(),
        "MANN"u8.ToArray(), "VALEO"u8.ToArray(), "DENSO"u8.ToArray(), "NGK"u8.ToArray(),
        "MAHLE"u8.ToArray(), "LEMFORDER"u8.ToArray(), "BILSTEIN"u8.ToArray(), "SKF"u8.ToArray()
    ];

    private static readonly byte[][] PrefixesUtf8 =
    [
        "0986"u8.ToArray(), "GDB"u8.ToArray(), "13.0460"u8.ToArray(), "315"u8.ToArray(),
        "HU"u8.ToArray(), "826"u8.ToArray(), "IK20"u8.ToArray(), "BKR6E"u8.ToArray(),
        "OX"u8.ToArray(), "354"u8.ToArray(), "22-"u8.ToArray(), "VKBA"u8.ToArray()
    ];

    public static void GenerateToFile(string filePath, int rowCount = DefaultRowCount, int seed = DefaultSeed)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var rng = new Random(seed);
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        var offset = 0;

        try
        {
            using var fs = new FileStream(
                filePath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: BufferSize,
                FileOptions.SequentialScan);

            ReadOnlySpan<byte> header = "PartId;Brand;Sku;Price;Stock;WeightGrams\n"u8;
            header.CopyTo(buffer);
            offset += header.Length;

            for (var i = 1; i <= rowCount; i++)
            {
                Utf8Formatter.TryFormat(i, buffer.AsSpan(offset), out var written);
                offset += written;
                buffer[offset++] = (byte)';';

                var brandIdx = rng.Next(BrandsUtf8.Length);
                var brand = BrandsUtf8[brandIdx];
                brand.CopyTo(buffer.AsSpan(offset));
                offset += brand.Length;
                buffer[offset++] = (byte)';';

                var prefix = PrefixesUtf8[brandIdx];
                prefix.CopyTo(buffer.AsSpan(offset));
                offset += prefix.Length;
                buffer[offset++] = (byte)'-';

                Utf8Formatter.TryFormat(rng.Next(1000, 999_999), buffer.AsSpan(offset), out written);
                offset += written;

                if (rng.NextDouble() < 0.15)
                {
                    buffer[offset++] = (byte)'-';
                    buffer[offset++] = (byte)'A';
                }
                buffer[offset++] = (byte)';';

                var priceCents = rng.Next(250, 85_000);
                Utf8Formatter.TryFormat(priceCents / 100, buffer.AsSpan(offset), out written);
                offset += written;
                buffer[offset++] = (byte)'.';

                var cents = priceCents % 100;
                buffer[offset++] = (byte)('0' + (cents / 10));
                buffer[offset++] = (byte)('0' + (cents % 10));
                buffer[offset++] = (byte)';';

                var stock = rng.NextDouble() < 0.30 ? 0 : rng.Next(1, 250);
                Utf8Formatter.TryFormat(stock, buffer.AsSpan(offset), out written);
                offset += written;
                buffer[offset++] = (byte)';';

                if (rng.NextDouble() > 0.05)
                {
                    Utf8Formatter.TryFormat(rng.Next(50, 25_000), buffer.AsSpan(offset), out written);
                    offset += written;
                }

                buffer[offset++] = (byte)'\n';

                if (offset >= FlushThreshold)
                {
                    fs.Write(buffer, 0, offset);
                    offset = 0;
                }
            }

            if (offset > 0)
            {
                fs.Write(buffer, 0, offset);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
