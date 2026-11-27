namespace Backend.DTOs;

public record PaymentResponse(
    Guid Id,
    string ServiceName,
    decimal Amount,
    string Status,
    DateTime CreatedAtUtc,
    string IdempotencyKey,
    bool IsReplay
);
