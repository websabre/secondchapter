using SecondChapter.Api.Features.Waitlist;
using SecondChapter.Application.Consent;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Waitlist;

namespace SecondChapter.UnitTests.Waitlist;

public class WaitlistDomainTests
{
    [Theory]
    [InlineData("9876543210", "+919876543210")]
    [InlineData("98765 43210", "+919876543210")]
    [InlineData("098765-43210", "+919876543210")]
    [InlineData("+91 98765 43210", "+919876543210")]
    [InlineData("919876543210", "+919876543210")]
    [InlineData("(+91) 6000000000", "+916000000000")]
    public void Accepts_indian_mobiles_in_common_forms(string input, string e164)
    {
        Assert.True(PhoneNumber.TryParse(input, out var phone));
        Assert.Equal(e164, phone.E164);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("5876543210")] // mobiles start 6-9
    [InlineData("+14155550123")]
    [InlineData("+0919876543210")]
    [InlineData("98765abc10")]
    [InlineData("+9876543210")]
    public void Refuses_other_numbers(string? input)
    {
        Assert.False(PhoneNumber.TryParse(input, out _));
    }

    [Fact]
    public void Phone_never_prints_in_full_by_accident()
    {
        PhoneNumber.TryParse("9876543210", out var phone);
        Assert.Equal("••••3210", phone.ToString());
        Assert.Equal("+91 98765 43210", phone.Formatted);
    }

    [Theory]
    [InlineData("  Lakshmi   Devi ", "Lakshmi Devi")]
    [InlineData("లక్ష్మి", "లక్ష్మి")]
    [InlineData("", null)]
    [InlineData("bad\u0007name", null)]
    public void Names_are_normalised(string input, string? expected)
    {
        Assert.Equal(expected, WaitlistEntry.NormalizeName(input));
    }

    [Fact]
    public void Names_over_80_characters_are_refused()
    {
        Assert.Null(WaitlistEntry.NormalizeName(new string('a', 81)));
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("=SUM(A1)", "'=SUM(A1)")]
    [InlineData("+91 98765 43210", "'+91 98765 43210")]
    [InlineData("-1", "'-1")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData(null, "")]
    public void Csv_cells_are_quoted_and_formula_safe(string? input, string expected)
    {
        Assert.Equal(expected, Csv.Cell(input));
    }

    [Fact]
    public void Waitlist_consent_v1_exists_in_english_and_telugu()
    {
        var consent = ConsentCatalog.Find("waitlist", 1);
        Assert.NotNull(consent);
        Assert.Contains("no other purpose", consent.Text["en"]);
        Assert.False(string.IsNullOrWhiteSpace(consent.Text["te"]));
        Assert.Equal(consent, ConsentCatalog.Latest("waitlist"));
    }
}
