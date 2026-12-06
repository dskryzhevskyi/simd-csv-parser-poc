using System.Globalization;
using System.Text;
using ZeroAllocCsv.Core.Models;

namespace ZeroAllocCsv.Core.Parsers;

public static class BaselineLinqParser
{
    public static AggregationResult ParseAndAggregate(byte[] rawBytes, int actualLength)
    {
        var content = Encoding.UTF8.GetString(rawBytes, 0, actualLength);
        var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var records = new List<PartRecordClass>(lines.Length);

        for (var i = 1; i < lines.Length; i++)
        {
            var cols = lines[i].Split(';');
            records.Add(new PartRecordClass
            {
                PartId = int.Parse(cols[0], CultureInfo.InvariantCulture),
                Brand = cols[1],
                Sku = cols[2],
                Price = decimal.Parse(cols[3], CultureInfo.InvariantCulture),
                Stock = int.Parse(cols[4], CultureInfo.InvariantCulture),
                WeightGrams = cols[5].Length > 0 ? int.Parse(cols[5], CultureInfo.InvariantCulture) : 0
            });
        }

        var boschInStock = records.Where(r => r.Brand == "BOSCH" && r.Stock > 0).ToList();
        return new AggregationResult(
            boschInStock.Count,
            boschInStock.Sum(r => (long)Math.Round(r.Price * 100m) * r.Stock));
    }
}
