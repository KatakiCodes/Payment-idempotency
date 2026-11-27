using System.Text.Json;
using Backend.Common;
using Backend.Data;
using Backend.DTOs;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public class PaymentService(PaymentDbContext dbContext, ILogger<PaymentService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public record ProcessPaymentResult(int StatusCode, object Response, bool IsReplay);

    public async Task<ProcessPaymentResult> ProcessPaymentAsync(string idempotencyKey, PaymentRequest request)
    {
        var payloadHash = HashHelper.ComputePayloadHash(request);

        // 1. Verificar se já existe um registro para a chave de idempotência
        var existingRecord = await dbContext.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.IdempotencyKey == idempotencyKey);

        if (existingRecord != null)
        {
            // Cenário 2: O registro já existe no banco
            if (existingRecord.Status == "COMPLETED")
            {
                // Se o hash do body mudou no retry: CONFLITO (409)
                if (!string.Equals(existingRecord.RequestPayloadHash, payloadHash, StringComparison.OrdinalIgnoreCase))
                {
                    logger.LogWarning("Conflito de idempotência para a chave '{Key}'. O payload enviado é diferente do payload original.", idempotencyKey);

                    return new ProcessPaymentResult(
                        StatusCodes.Status409Conflict,
                        new
                        {
                            error = "Idempotency Conflict",
                            message = "A chave de idempotência já foi utilizada com dados diferentes (valor ou serviço alterados).",
                            idempotencyKey,
                            expectedHash = existingRecord.RequestPayloadHash,
                            providedHash = payloadHash
                        },
                        false
                    );
                }

                // Se o hash for idêntico: retorna a response original gravada no banco (REPLAY)
                logger.LogInformation("Replay de resposta para a chave idempotente '{Key}'. Retornando resposta gravada no banco.", idempotencyKey);

                try
                {
                    var cachedResponse = JsonSerializer.Deserialize<PaymentResponse>(existingRecord.ResponseBody, JsonOptions);
                    if (cachedResponse != null)
                    {
                        var replayed = cachedResponse with { IsReplay = true };
                        return new ProcessPaymentResult(existingRecord.ResponseStatusCode, replayed, true);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Erro ao desserializar response armazenada para a chave '{Key}'", idempotencyKey);
                }

                return new ProcessPaymentResult(existingRecord.ResponseStatusCode, existingRecord.ResponseBody, true);
            }
        }

        // Cenário 1: Nova requisição com transação atômica no banco
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        try
        {
            // Simulação de erro no banco de dados para demonstrar o Cenário 1 (rollback atômico)
            if (request.SimulateDatabaseError)
            {
                logger.LogWarning("Simulação de falha no banco de dados acionada para a chave '{Key}'.", idempotencyKey);
                throw new InvalidOperationException("Falha simulada no banco de dados durante a execução da transação.");
            }

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                ServiceName = request.ServiceName.Trim(),
                Amount = request.Amount,
                Status = "Approved",
                CreatedAtUtc = DateTime.UtcNow
            };

            var paymentResponse = new PaymentResponse(
                payment.Id,
                payment.ServiceName,
                payment.Amount,
                payment.Status,
                payment.CreatedAtUtc,
                idempotencyKey,
                false
            );

            var idempotencyRecord = new IdempotencyRecord
            {
                IdempotencyKey = idempotencyKey,
                RequestPayloadHash = payloadHash,
                Status = "COMPLETED",
                ResponseStatusCode = StatusCodes.Status201Created,
                ResponseBody = JsonSerializer.Serialize(paymentResponse, JsonOptions),
                CreatedAtUtc = DateTime.UtcNow,
                PaymentId = payment.Id
            };

            dbContext.Payments.Add(payment);
            dbContext.IdempotencyRecords.Add(idempotencyRecord);

            // Persiste ambos de forma atômica
            await dbContext.SaveChangesAsync();
            await transaction.CommitAsync();

            logger.LogInformation("Pagamento {PaymentId} e IdempotencyRecord gravados com sucesso na transação.", payment.Id);

            return new ProcessPaymentResult(StatusCodes.Status201Created, paymentResponse, false);
        }
        catch (Exception ex)
        {
            // Se algo der errado a nível de banco, reverte tudo (Rollback)
            await transaction.RollbackAsync();
            logger.LogError(ex, "Erro ao processar transação atômica para a chave '{Key}'. Transação revertida.", idempotencyKey);

            return new ProcessPaymentResult(
                StatusCodes.Status500InternalServerError,
                new
                {
                    error = "Database Error",
                    message = ex.Message,
                    idempotencyKey,
                    detail = "A transação foi revertida de forma atômica. Nem o pagamento nem a chave de idempotência foram persistidos. A chave pode ser reenviada com novos dados."
                },
                false
            );
        }
    }

    public async Task<List<Payment>> GetAllPaymentsAsync()
    {
        return await dbContext.Payments
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync();
    }

    public async Task<List<IdempotencyRecord>> GetAllIdempotencyRecordsAsync()
    {
        return await dbContext.IdempotencyRecords
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        dbContext.IdempotencyRecords.RemoveRange(dbContext.IdempotencyRecords);
        dbContext.Payments.RemoveRange(dbContext.Payments);
        await dbContext.SaveChangesAsync();
    }
}
