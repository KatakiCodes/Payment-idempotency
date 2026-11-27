using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public record PaymentRequest(
    [Required(ErrorMessage = "O nome do serviço é obrigatório.")]
    string ServiceName,

    [Range(0.01, double.MaxValue, ErrorMessage = "O valor deve ser maior que zero.")]
    decimal Amount,

    bool SimulateDatabaseError = false
);
