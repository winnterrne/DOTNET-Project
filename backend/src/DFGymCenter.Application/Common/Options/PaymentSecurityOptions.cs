namespace DFGymCenter.Application.Common.Options;

public sealed class PaymentSecurityOptions
{
    public const string SectionName = "PaymentSettings";

    public string LegacyHashSecret { get; set; } = string.Empty;
}
