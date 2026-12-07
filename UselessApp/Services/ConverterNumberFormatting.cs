using System.Globalization;
using System.Text.RegularExpressions;

namespace UselessApp.Services;

public static class ConverterNumberFormatting
{
    public static string Result(double value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("#,##0.##", CultureInfo.InvariantCulture);

    // Group only the integer portion; keep the source's decimal precision intact.
    public static string Published(string value) => Regex.Replace(value.TrimStart('+'), @"^(-?)(\d+)(.*)$",
        match => match.Groups[1].Value + Regex.Replace(match.Groups[2].Value, @"\B(?=(\d{3})+(?!\d))", ",") + match.Groups[3].Value);
}
