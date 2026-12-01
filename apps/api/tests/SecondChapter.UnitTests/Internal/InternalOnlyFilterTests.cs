using SecondChapter.Api.Internal;

namespace SecondChapter.UnitTests.Internal;

public class InternalOnlyFilterTests
{
    private static readonly InternalApiOptions Options = new() { Port = 8081, Key = "correct-key" };

    [Fact]
    public void Public_port_is_refused_even_with_the_right_key()
    {
        Assert.Equal(InternalAccess.WrongPort, InternalOnlyFilter.Evaluate(Options, 8080, "correct-key"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong-key")]
    [InlineData("correct-key ")]
    public void Internal_port_requires_the_exact_key(string? key)
    {
        Assert.Equal(InternalAccess.BadKey, InternalOnlyFilter.Evaluate(Options, 8081, key));
    }

    [Fact]
    public void Internal_port_with_right_key_is_allowed()
    {
        Assert.Equal(InternalAccess.Allowed, InternalOnlyFilter.Evaluate(Options, 8081, "correct-key"));
    }

    [Fact]
    public void Missing_configured_key_fails_closed()
    {
        var noKey = new InternalApiOptions { Port = 8081, Key = "" };
        Assert.Equal(InternalAccess.NotConfigured, InternalOnlyFilter.Evaluate(noKey, 8081, ""));
    }
}
