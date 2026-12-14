using Microsoft.AspNetCore.Mvc;
using WithSaga.InventoryService.Contracts;
using WithSaga.InventoryService.Services;

namespace WithSaga.InventoryService.Controllers;

[ApiController]
[Route("api/inventory")]
[Produces("application/json")]
public class InventoryController : ControllerBase
{
    private readonly StockService _stock;

    public InventoryController(StockService stock)
    {
        _stock = stock;
    }

    /// <summary>
    /// Reserves stock and commits that change in the Inventory database.
    /// A repeated reserve for the same order returns the existing reservation without taking stock again.
    /// When Inventory:SimulateFailure is true, nothing is saved and this action returns HTTP 500.
    /// </summary>
    [HttpPost("reserve")]
    [ProducesResponseType(typeof(ApiMessage), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiMessage), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiMessage), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Reserve(StockRequest request, CancellationToken cancellationToken)
    {
        var result = await _stock.ReserveAsync(request, cancellationToken);
        return StatusCode(result.StatusCode, new ApiMessage { Message = result.Message });
    }

    /// <summary>
    /// Returns reserved stock to available and deletes the reservation. Compensation after payment fails.
    /// </summary>
    // Demo only: no authentication. In production, only the orchestrator should be able to call this.
    [HttpPost("release")]
    [ProducesResponseType(typeof(ApiMessage), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiMessage), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Release(ReleaseRequest request, CancellationToken cancellationToken)
    {
        var result = await _stock.ReleaseAsync(request, cancellationToken);
        return StatusCode(result.StatusCode, new ApiMessage { Message = result.Message });
    }
}
