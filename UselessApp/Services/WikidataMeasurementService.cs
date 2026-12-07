using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace UselessApp.Services;

public sealed record WikidataSearchItem(string Id, string Label, string Description);
public sealed record WikidataMeasurement(string Id, string EntityId, string Label, string Property,
    string Kind, double BaseValue, string DisplayValue, string Context, string Evidence, string? ReferenceUrl)
{
    public string SourceUrl => $"https://www.wikidata.org/wiki/{EntityId}";
    // Length BaseValue is stored in inches; retain the original reported value separately.
    public string LengthEquivalents => Kind == "length"
        ? $"≈ {ConverterNumberFormatting.Result(BaseValue / 12)} feet · {ConverterNumberFormatting.Result(BaseValue * .0254)} meters"
        : string.Empty;
    public string UnitName => $"{Label} — {Property}: {DisplayValue}" + (Context.Length > 0 ? $" ({Context})" : "");
}
public sealed record WikidataSelection(WikidataMeasurement Measurement, bool AsSource);

public sealed class WikidataMeasurementService(HttpClient http, IMemoryCache cache)
{
    private const string Api = "https://www.wikidata.org/w/api.php";
    private static readonly Dictionary<string, (string Kind, double Factor, string Symbol)> Units = new()
    {
        ["Q11573"] = ("length", 1 / .0254, "m"),
        ["Q174728"] = ("length", 1 / 2.54, "cm"),
        ["Q174789"] = ("length", 1 / 25.4, "mm"),
        ["Q828224"] = ("length", 1000 / .0254, "km"),
        ["Q218593"] = ("length", 1, "in"),
        ["Q3710"] = ("length", 12, "ft"),
        ["Q482798"] = ("length", 36, "yd"),
        ["Q11570"] = ("mass", 1, "kg"),
        ["Q41803"] = ("mass", .001, "g"),
        ["Q191118"] = ("mass", 1000, "t"),
        ["Q100995"] = ("mass", .45359237, "lb"),
        ["Q48013"] = ("mass", .028349523125, "oz"),
        ["Q613726"] = ("mass", 1e21, "Yg")
    };
    private static readonly Dictionary<string, string> Properties = new()
    {
        ["P2048"] = "Height", ["P2043"] = "Length", ["P2067"] = "Mass"
    };
    private static readonly Dictionary<string, string> ContextProperties = new()
    {
        ["P518"] = "Applies to", ["P459"] = "Method", ["P1480"] = "Sourcing",
        ["P585"] = "As of", ["P580"] = "From", ["P582"] = "Until", ["P1013"] = "Criterion"
    };

    public async Task<IReadOnlyList<WikidataSearchItem>> SearchAsync(string query, CancellationToken token = default)
    {
        query = query.Trim();
        if (query.Length is < 2 or > 100) return [];
        return await cache.GetOrCreateAsync("wikidata:search:" + query.ToLowerInvariant(), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            using var json = await ReadAsync($"{Api}?action=wbsearchentities&search={Uri.EscapeDataString(query)}&language=en&uselang=en&type=item&limit=8&format=json", token);
            if (!json.RootElement.TryGetProperty("search", out var results)) return (IReadOnlyList<WikidataSearchItem>)[];
            return results.EnumerateArray().Where(e => ValidId(Text(e, "id")))
                .Select(e => new WikidataSearchItem(Text(e, "id"), Text(e, "label"), Text(e, "description"))).ToArray();
        }) ?? [];
    }

    public async Task<IReadOnlyList<WikidataMeasurement>> GetMeasurementsAsync(string entityId, CancellationToken token = default)
    {
        if (!ValidId(entityId)) throw new ArgumentException("Invalid Wikidata item ID.", nameof(entityId));
        return await cache.GetOrCreateAsync("wikidata:measurements:" + entityId, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            using var json = await ReadAsync($"https://www.wikidata.org/wiki/Special:EntityData/{entityId}.json", token);
            if (!json.RootElement.TryGetProperty("entities", out var entities) || !entities.TryGetProperty(entityId, out var entity))
                return (IReadOnlyList<WikidataMeasurement>)[];
            var labels = new Dictionary<string, string>();
            if (entity.TryGetProperty("claims", out var claims))
            {
                var ids = Properties.Keys.Where(p => claims.TryGetProperty(p, out _))
                    .SelectMany(p => claims.GetProperty(p).EnumerateArray())
                    .Where(s => s.TryGetProperty("qualifiers", out _))
                    .SelectMany(s => s.GetProperty("qualifiers").EnumerateObject())
                    .Where(p => ContextProperties.ContainsKey(p.Name))
                    .SelectMany(p => p.Value.EnumerateArray())
                    .Select(s => Value(s)).Where(v => v.ValueKind == JsonValueKind.Object)
                    .Select(v => Text(v, "id")).Where(ValidId).Distinct().Take(40).ToArray();
                if (ids.Length > 0)
                {
                    using var labelJson = await ReadAsync($"{Api}?action=wbgetentities&ids={string.Join("|", ids)}&props=labels&languages=en&format=json", token);
                    if (labelJson.RootElement.TryGetProperty("entities", out var labelEntities))
                        foreach (var item in labelEntities.EnumerateObject())
                            labels[item.Name] = EnglishLabel(item.Value, item.Name);
                }
            }
            return ParseMeasurements(entityId, entity, labels);
        }) ?? [];
    }

    public static IReadOnlyList<WikidataMeasurement> ParseMeasurements(string entityId, JsonElement entity,
        IReadOnlyDictionary<string, string>? labels = null)
    {
        var result = new List<WikidataMeasurement>();
        if (!entity.TryGetProperty("claims", out var claims)) return result;
        foreach (var (propertyId, propertyName) in Properties)
        {
            if (!claims.TryGetProperty(propertyId, out var statements)) continue;
            // Preferred values first, but keep differently dated or qualified values selectable.
            foreach (var statement in statements.EnumerateArray().OrderByDescending(s => Text(s, "rank") == "preferred"))
            {
                if (Text(statement, "rank") == "deprecated" || !statement.TryGetProperty("mainsnak", out var snak)) continue;
                var value = Value(snak);
                if (value.ValueKind != JsonValueKind.Object) continue;
                var unitId = Text(value, "unit").Split('/').Last();
                if (!Units.TryGetValue(unitId, out var unit) ||
                    unit.Kind != (propertyId == "P2067" ? "mass" : "length") || !PositiveNumber(Text(value, "amount"), out var amount)) continue;
                var factor = amount * unit.Factor;
                if (!double.IsFinite(factor) || factor <= 0) continue;
                var context = new List<string>();
                var reportedAverage = false;
                if (statement.TryGetProperty("qualifiers", out var qualifiers))
                    foreach (var (key, name) in ContextProperties)
                        if (qualifiers.TryGetProperty(key, out var values))
                            foreach (var qualifier in values.EnumerateArray())
                            {
                                var v = Value(qualifier);
                                var id = Text(v, "id");
                                var description = id.Length > 0 ? labels?.GetValueOrDefault(id) ?? id : FormatDate(v);
                                if (description.Length > 0) context.Add($"{name}: {description}");
                                if (key == "P459" && Regex.IsMatch(description, "^(arithmetic mean|geometric mean|harmonic mean|mean|average)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                                    reportedAverage = true;
                            }
                var evidence = reportedAverage
                    ? "Reported average" : "Reported value; exactness not established";
                var display = $"{ConverterNumberFormatting.Published(Text(value, "amount"))} {unit.Symbol}";
                var lowerText = Text(value, "lowerBound");
                var upperText = Text(value, "upperBound");
                if (double.TryParse(lowerText, NumberStyles.Float, CultureInfo.InvariantCulture, out var lower) &&
                    double.TryParse(upperText, NumberStyles.Float, CultureInfo.InvariantCulture, out var upper) &&
                    double.IsFinite(lower) && double.IsFinite(upper) && lower <= amount && amount <= upper && lower != upper)
                {
                    display += $" (range {ConverterNumberFormatting.Published(lowerText)}–{ConverterNumberFormatting.Published(upperText)} {unit.Symbol})";
                    evidence += "; supplied bounds retained";
                }
                string? reference = null;
                if (statement.TryGetProperty("references", out var references))
                    reference = references.EnumerateArray().Where(r => r.TryGetProperty("snaks", out var s) && s.TryGetProperty("P854", out _))
                        .SelectMany(r => r.GetProperty("snaks").GetProperty("P854").EnumerateArray())
                        .Select(r => Value(r)).Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString())
                        .FirstOrDefault(url => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "https" or "http");
                var idText = Text(statement, "id");
                if (idText.Length == 0) continue;
                result.Add(new(idText, entityId, EnglishLabel(entity, entityId), propertyName, unit.Kind, factor,
                    display, string.Join(" · ", context), evidence, reference));
            }
        }
        return result.Take(100).ToArray();
    }

    private async Task<JsonDocument> ReadAsync(string url, CancellationToken token)
    {
        using var response = await http.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
        if (json.RootElement.TryGetProperty("error", out _))
        {
            json.Dispose();
            throw new HttpRequestException("Wikidata could not complete this lookup.");
        }
        return json;
    }
    private static bool ValidId(string id) => Regex.IsMatch(id, "^Q[1-9][0-9]{0,12}$", RegexOptions.CultureInvariant);
    private static bool PositiveNumber(string text, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number) && number > 0;
    private static string Text(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static JsonElement Value(JsonElement snak) => snak.TryGetProperty("datavalue", out var v) && v.TryGetProperty("value", out var value) ? value : default;
    private static string EnglishLabel(JsonElement entity, string fallback) => entity.TryGetProperty("labels", out var l) && l.TryGetProperty("en", out var en) ? Text(en, "value") : fallback;
    private static string FormatDate(JsonElement value)
    {
        var time = Text(value, "time").TrimStart('+');
        if (time.Length < 10 || !value.TryGetProperty("precision", out var precision)) return "";
        var p = precision.GetInt32();
        return p >= 11 ? time[..10] : p >= 10 ? time[..7] : time[..4] + (p < 9 ? " (approximate date)" : "");
    }
}
