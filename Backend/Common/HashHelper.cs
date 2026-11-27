using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Backend.DTOs;

namespace Backend.Common;

public static class HashHelper
{
    public static string ComputeSha256(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hash);
    }

    public static string ComputePayloadHash(PaymentRequest request)
    {
        // Formato canônico: serviceName normalizado e amount com 2 casas decimais invariant
        var canonical = $"{request.ServiceName.Trim().ToLowerInvariant()}:{request.Amount.ToString("F2", CultureInfo.InvariantCulture)}";
        return ComputeSha256(canonical);
    }
}
