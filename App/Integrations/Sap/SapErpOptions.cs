namespace PharmaWms.Infrastructure.Integrations;

public sealed class SapErpOptions
{
    public const string SectionName = "SapErp";
    public bool UseMock { get; set; } = true;
    public string BaseUrl { get; set; } = "https://sap-s4hana.local/sap/opu/odata/sap";
    public string CompanyCode { get; set; } = "1000";
    public string PlantCode { get; set; } = "PL01";
    public string? ApiKeyOrToken { get; set; }
}
