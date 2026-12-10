using System.Text.RegularExpressions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;

namespace PharmaWms.Application.Services;

[Service(ServiceLifetimeKind.Singleton)]
public sealed partial class Gs1BarcodeRfidParser : IBarcodeRfidParser
{
    [GeneratedRegex(@"\(01\)(\d{8,14})", RegexOptions.Compiled)]
    private static partial Regex Gs1GtinRegex();

    [GeneratedRegex(@"\(10\)([A-Za-z0-9\-_]+)", RegexOptions.Compiled)]
    private static partial Regex Gs1BatchRegex();

    public ParsedScanCode Parse(string rawCode)
    {
        var trimmed = rawCode.Trim();
        var gtinMatch = Gs1GtinRegex().Match(trimmed);
        var batchMatch = Gs1BatchRegex().Match(trimmed);

        var gtin = gtinMatch.Success ? gtinMatch.Groups[1].Value : null;
        var batch = batchMatch.Success ? batchMatch.Groups[1].Value : null;
        var normalized = batch ?? trimmed;

        return new ParsedScanCode(trimmed, gtin, batch, normalized);
    }
}

