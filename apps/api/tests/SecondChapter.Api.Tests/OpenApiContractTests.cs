using System.Text.Json;
using System.Text.Json.Nodes;
using SecondChapter.Api.Tests.Infrastructure;

namespace SecondChapter.Api.Tests;

/// <summary>
/// Keeps /packages/contracts/openapi/v1.json in sync with the running API.
/// To accept an intended change: UPDATE_CONTRACTS=1 dotnet test, then commit the file.
/// </summary>
[Collection(ApiCollection.Name)]
public class OpenApiContractTests(ApiFixture fixture)
{
    [Fact]
    public async Task Published_contract_matches_the_api()
    {
        await using var factory = fixture.CreateFactory();
        var served = Normalize(await factory.CreateClient().GetStringAsync("/openapi/v1.json"));

        Assert.DoesNotContain("/admin/", served); // admin endpoints never appear in the public contract
        Assert.Contains("/v1/status", served);

        var path = Path.Combine(FindRepoRoot(), "packages", "contracts", "openapi", "v1.json");
        if (Environment.GetEnvironmentVariable("UPDATE_CONTRACTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, served);
        }

        Assert.True(File.Exists(path), $"Missing {path}. Run: UPDATE_CONTRACTS=1 dotnet test");
        var committed = Normalize(await File.ReadAllTextAsync(path));
        Assert.True(committed == served,
            "OpenAPI contract drifted from packages/contracts/openapi/v1.json. If intended, run UPDATE_CONTRACTS=1 dotnet test and commit.");
    }

    private static string Normalize(string json) =>
        JsonNode.Parse(json)!.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "packages", "contracts")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repo root (with packages/contracts) not found.");
    }
}
