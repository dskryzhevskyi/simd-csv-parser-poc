namespace ZeroAllocCsv.Core.Models;

public sealed class PartRecordClass
{
    public int PartId { get; set; }
    public string Brand { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public int WeightGrams { get; set; }
}
