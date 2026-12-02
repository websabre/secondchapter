using System.Collections.Frozen;
using System.Text.Json;

namespace SecondChapter.Application.Consent;

/// <summary>One versioned consent wording, in every UI language.</summary>
public sealed record ConsentText(string Purpose, int Version, IReadOnlyDictionary<string, string> Text)
{
    public string For(string language) => Text.TryGetValue(language, out var t) ? t : Text["en"];
}

/// <summary>
/// Consent wordings from packages/contracts/consent/{purpose}.v{n}.json, embedded at build time.
/// The text stored with a record is always the server's copy for the version the client says it showed.
/// </summary>
public static class ConsentCatalog
{
    private static readonly FrozenDictionary<(string, int), ConsentText> All = Load();

    public static ConsentText? Find(string purpose, int version) => All.GetValueOrDefault((purpose, version));

    public static ConsentText Latest(string purpose) =>
        All.Values.Where(c => c.Purpose == purpose).MaxBy(c => c.Version)
        ?? throw new InvalidOperationException($"No consent text for purpose '{purpose}'.");

    private static FrozenDictionary<(string, int), ConsentText> Load()
    {
        var assembly = typeof(ConsentCatalog).Assembly;
        var result = new Dictionary<(string, int), ConsentText>();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("consent.", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var doc = JsonDocument.Parse(stream);
            var root = doc.RootElement;
            var text = root.GetProperty("text").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
            var consent = new ConsentText(root.GetProperty("purpose").GetString()!, root.GetProperty("version").GetInt32(), text);
            result[(consent.Purpose, consent.Version)] = consent;
        }

        return result.ToFrozenDictionary();
    }
}
