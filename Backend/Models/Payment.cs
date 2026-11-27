namespace Backend.Models;

public class Payment
{
    public Guid Id { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Approved";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
