using Backend.Data;
using Backend.DTOs;
using Backend.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Configuração do SQLite com EF Core
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
                       ?? "Data Source=payments.db";
builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseSqlite(connectionString));

// Registro dos serviços de domínio
builder.Services.AddScoped<PaymentService>();

// Configuração de CORS para o frontend Angular (localhost:4200 e genérico para desenvolvimento)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin => true)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .WithExposedHeaders("X-Idempotency-Replayed");
    });
});

builder.Services.AddOpenApi();

var app = builder.Build();

// Garantir que o banco de dados SQLite e suas tabelas sejam criados automaticamente
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
    await db.Database.EnsureCreatedAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowFrontend");
app.UseHttpsRedirection();

// ==============================================================================
// ENDPOINTS
// ==============================================================================

// POST /api/payments - Processa o pagamento garantindo idempotência
app.MapPost("/api/payments", async (
    [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
    [FromBody] PaymentRequest request,
    [FromServices] PaymentService paymentService,
    HttpResponse httpResponse) =>
{
    if (string.IsNullOrWhiteSpace(idempotencyKey))
    {
        return Results.BadRequest(new
        {
            error = "Bad Request",
            message = "O cabeçalho 'Idempotency-Key' é obrigatório para processar o pagamento."
        });
    }

    if (string.IsNullOrWhiteSpace(request.ServiceName))
    {
        return Results.BadRequest(new
        {
            error = "Bad Request",
            message = "O nome do serviço é obrigatório."
        });
    }

    if (request.Amount <= 0)
    {
        return Results.BadRequest(new
        {
            error = "Bad Request",
            message = "O valor do pagamento deve ser maior que zero."
        });
    }

    var result = await paymentService.ProcessPaymentAsync(idempotencyKey.Trim(), request);

    if (result.IsReplay)
    {
        httpResponse.Headers["X-Idempotency-Replayed"] = "true";
    }

    return Results.Json(result.Response, statusCode: result.StatusCode);
})
.WithName("ProcessPayment");

// GET /api/payments - Lista pagamentos gravados no banco
app.MapGet("/api/payments", async ([FromServices] PaymentService paymentService) =>
{
    var payments = await paymentService.GetAllPaymentsAsync();
    return Results.Ok(payments);
})
.WithName("GetPayments");

// GET /api/idempotency-records - Lista registros de idempotência gravados no banco
app.MapGet("/api/idempotency-records", async ([FromServices] PaymentService paymentService) =>
{
    var records = await paymentService.GetAllIdempotencyRecordsAsync();
    return Results.Ok(records);
})
.WithName("GetIdempotencyRecords");

// DELETE /api/payments/reset - Limpa os dados para facilitar testes do simulador
app.MapDelete("/api/payments/reset", async ([FromServices] PaymentService paymentService) =>
{
    await paymentService.ResetDatabaseAsync();
    return Results.Ok(new { message = "Banco de dados limpo com sucesso." });
})
.WithName("ResetPayments");

app.Run();
