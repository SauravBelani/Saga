using Microsoft.EntityFrameworkCore;
using Npgsql;
using WithSaga.PaymentService.Contracts;
using WithSaga.PaymentService.Data;
using WithSaga.PaymentService.Models;

namespace WithSaga.PaymentService.Services;

/// <summary>
/// Charges a customer in the Payment database. It does not know about stock or order status.
/// </summary>
public class PaymentProcessor
{
    private readonly PaymentDbContext _db;
    private readonly IConfiguration _configuration;

    public PaymentProcessor(PaymentDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public async Task<ChargeOutcome> ChargeAsync(ChargePaymentRequest request, CancellationToken cancellationToken)
    {
        // A repeated charge for the same order gets the first charge's answer instead of an error.
        var existing = await _db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(row => row.OrderId == request.OrderId, cancellationToken);

        if (existing is not null)
        {
            return AlreadyProcessed(existing);
        }

        var simulateFailure = _configuration.GetValue<bool>("Payment:SimulateFailure");
        var status = simulateFailure ? PaymentStatus.Failed : PaymentStatus.Completed;

        var payment = new Payment
        {
            OrderId = request.OrderId,
            Amount = request.Amount,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Payments.Add(payment);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two requests for the same order raced past the check above, and the unique index stopped the second one.
            // Answer with the row that won, so the caller sees the real outcome instead of a crash.
            var original = await _db.Payments.AsNoTracking()
                .SingleAsync(row => row.OrderId == request.OrderId, cancellationToken);
            return AlreadyProcessed(original);
        }

        if (simulateFailure)
        {
            // A declined card is an expected business outcome, not a server error, so it is a 4xx.
            // The orchestrator treats a 4xx as a definite failure and a 5xx as "outcome unknown".
            return ChargeOutcome.FromPayment(
                StatusCodes.Status402PaymentRequired,
                Map(payment, $"Simulated payment decline for order {payment.OrderId}. Payment {payment.Id} is saved as Failed in the Payment database."));
        }

        return ChargeOutcome.FromPayment(
            StatusCodes.Status200OK,
            Map(payment, $"Charged {payment.Amount:0.00} for order {payment.OrderId}. Payment {payment.Id} is Completed and committed in the Payment database."));
    }

    private static ChargeOutcome AlreadyProcessed(Payment payment) => ChargeOutcome.FromPayment(
        payment.Status == PaymentStatus.Completed ? StatusCodes.Status200OK : StatusCodes.Status402PaymentRequired,
        Map(payment, $"Order {payment.OrderId} was already processed. Payment {payment.Id} is {payment.Status}."));

    private static PaymentResponse Map(Payment payment, string message) => new()
    {
        Message = message,
        PaymentId = payment.Id,
        OrderId = payment.OrderId,
        Amount = payment.Amount,
        Status = payment.Status.ToString()
    };
}

public sealed class ChargeOutcome
{
    public int StatusCode { get; private init; }

    public string? ErrorMessage { get; private init; }

    public PaymentResponse? Payment { get; private init; }

    public static ChargeOutcome Fail(int statusCode, string message) => new()
    {
        StatusCode = statusCode,
        ErrorMessage = message
    };

    public static ChargeOutcome FromPayment(int statusCode, PaymentResponse payment) => new()
    {
        StatusCode = statusCode,
        Payment = payment
    };
}
