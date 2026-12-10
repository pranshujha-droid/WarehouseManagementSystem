namespace PharmaWms.Application.Common.Interfaces;

public sealed record ParsedScanCode(
    string RawCode,
    string? ExtractedGtin,
    string? ExtractedBatchNumber,
    string NormalizedLookup);

public interface IBarcodeRfidParser
{
    ParsedScanCode Parse(string rawCode);
}
