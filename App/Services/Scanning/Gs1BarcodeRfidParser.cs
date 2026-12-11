using System.Text.RegularExpressions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Domain.Attributes;

namespace PharmaWms.Application.Services;

[Service(ServiceLifetimeKind.Singleton)]
public sealed partial class Gs1BarcodeRfidParser : IBarcodeRfidParser
{
    private const char Fnc1 = '\u001D';

    [GeneratedRegex(@"\(01\)(\d{8,14})", RegexOptions.Compiled)]
    private static partial Regex ParenGtinRegex();

    [GeneratedRegex(@"\(10\)([^\(\u001D]+)", RegexOptions.Compiled)]
    private static partial Regex ParenBatchRegex();

    public ParsedScanCode Parse(string rawCode)
    {
        var trimmed = rawCode.Trim();
        if (trimmed.Contains("(01)") || trimmed.Contains("(10)"))
        {
            var gtinMatch = ParenGtinRegex().Match(trimmed);
            var batchMatch = ParenBatchRegex().Match(trimmed);
            var gtin = gtinMatch.Success ? NormalizeGtin14(gtinMatch.Groups[1].Value) : null;
            var batch = batchMatch.Success ? batchMatch.Groups[1].Value.Trim() : null;
            return new ParsedScanCode(trimmed, gtin, batch, batch ?? trimmed);
        }

        // Unparenthesized GS1-128 with optional FNC1 (ASCII 29) separators
        string? rawGtin = null;
        string? rawBatch = null;
        var span = trimmed.AsSpan();
        var i = 0;

        while (i < span.Length)
        {
            if (span[i] == Fnc1)
            {
                i++;
                continue;
            }

            if (i + 16 <= span.Length && span[i] == '0' && span[i + 1] == '1')
            {
                rawGtin = span.Slice(i + 2, 14).ToString();
                i += 16;
                continue;
            }

            if (i + 8 <= span.Length && span[i] == '1' && span[i + 1] == '7')
            {
                i += 8; // AI 17 YYMMDD fixed 6 chars
                continue;
            }

            if (i + 2 < span.Length && span[i] == '1' && span[i + 1] == '0')
            {
                var rest = span[(i + 2)..];
                var sepIdx = rest.IndexOf(Fnc1);
                rawBatch = (sepIdx >= 0 ? rest[..sepIdx] : rest).ToString().Trim();
                break;
            }

            break;
        }

        return new ParsedScanCode(trimmed, rawGtin, rawBatch, rawBatch ?? trimmed);
    }

    private static string NormalizeGtin14(string gtin) => gtin.PadLeft(14, '0');
}
