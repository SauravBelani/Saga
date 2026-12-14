using System.ComponentModel.DataAnnotations;

namespace WithSaga.InventoryService.Contracts;

public class StockRequest
{
    [Range(1, int.MaxValue)]
    public int OrderId { get; set; }

    [Required]
    [MaxLength(64)]
    public string ProductId { get; set; } = "";

    [Range(1, 1000)]
    public int Quantity { get; set; }
}

/// <summary>
/// Release finds the reservation by order, so the order ID is all it needs.
/// The product and quantity come from the stored reservation row.
/// </summary>
public class ReleaseRequest
{
    [Range(1, int.MaxValue)]
    public int OrderId { get; set; }
}

public class ApiMessage
{
    public string Message { get; set; } = "";
}
