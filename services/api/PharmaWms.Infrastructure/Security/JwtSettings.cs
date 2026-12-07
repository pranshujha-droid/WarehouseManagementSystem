namespace PharmaWms.Infrastructure.Security;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "PharmaWms.Api";
    public string Audience { get; set; } = "PharmaWms.Clients";
    public string SigningKey { get; set; } = "DEV_ONLY_CHANGE_ME_PHARMA_WMS_SUPER_SECRET_KEY_2026_32CHARS!";
    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshTokenDays { get; set; } = 7;
}
