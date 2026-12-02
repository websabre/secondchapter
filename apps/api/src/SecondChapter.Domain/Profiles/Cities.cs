namespace SecondChapter.Domain.Profiles;

/// <summary>A city members can live in and search from. Coordinates are approximate city centres.</summary>
public sealed record City(string Code, string Name, string State, double Latitude, double Longitude);

/// <summary>
/// Launch cities and nearby towns (Telangana and Andhra Pradesh). Members pick from this list, never free
/// text, so filters are exact. Add a city here (with its state) to open it.
/// </summary>
public static class Cities
{
    public const string Telangana = "TS";
    public const string AndhraPradesh = "AP";

    public static readonly IReadOnlyList<City> All =
    [
        new("hyderabad", "Hyderabad", Telangana, 17.385, 78.4867),
        new("secunderabad", "Secunderabad", Telangana, 17.4399, 78.4983),
        new("warangal", "Warangal", Telangana, 17.9689, 79.5941),
        new("karimnagar", "Karimnagar", Telangana, 18.4386, 79.1288),
        new("khammam", "Khammam", Telangana, 17.2473, 80.1514),
        new("nizamabad", "Nizamabad", Telangana, 18.6725, 78.0941),
        new("visakhapatnam", "Visakhapatnam", AndhraPradesh, 17.6868, 83.2185),
        new("vizianagaram", "Vizianagaram", AndhraPradesh, 18.1067, 83.3956),
        new("srikakulam", "Srikakulam", AndhraPradesh, 18.2949, 83.8938),
        new("anakapalle", "Anakapalle", AndhraPradesh, 17.6913, 83.0039),
        new("kakinada", "Kakinada", AndhraPradesh, 16.9891, 82.2475),
        new("rajahmundry", "Rajahmundry", AndhraPradesh, 17.0005, 81.804),
        new("vijayawada", "Vijayawada", AndhraPradesh, 16.5062, 80.648),
        new("guntur", "Guntur", AndhraPradesh, 16.3067, 80.4365),
    ];

    private static readonly Dictionary<string, City> ByCode = All.ToDictionary(c => c.Code);

    public static City? Find(string? code) => code is not null && ByCode.TryGetValue(code, out var c) ? c : null;

    /// <summary>Great-circle distance in kilometres.</summary>
    public static double DistanceKm(City a, City b)
    {
        const double r = 6371;
        double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(b.Latitude - a.Latitude);
        var dLon = Rad(b.Longitude - a.Longitude);
        var h = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(Rad(a.Latitude)) * Math.Cos(Rad(b.Latitude)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * r * Math.Asin(Math.Sqrt(h));
    }

    public static readonly IReadOnlyList<string> Languages = ["te", "en", "hi", "ur", "ta", "kn", "mr", "or"];
}
