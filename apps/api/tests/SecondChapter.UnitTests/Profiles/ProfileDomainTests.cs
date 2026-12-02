using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Safety;
using SecondChapter.Infrastructure.Profiles;
using SkiaSharp;

namespace SecondChapter.UnitTests.Profiles;

public class ProfileDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Required_fields_and_custody_only_when_there_are_children()
    {
        var c = ChapterCard.Empty(Guid.NewGuid(), Now);
        Assert.Equal(["marital_status", "children", "living_arrangement", "relocation"], c.Missing());

        Assert.Throws<ArgumentException>(() => c.Set(MaritalStatus.Divorced, 1, null, LivingArrangement.Alone, null, Relocation.Willing, null, Now));
        c.Set(MaritalStatus.Divorced, 0, ChildrenLiveWith.WithMe, LivingArrangement.Alone, null, Relocation.Willing, null, Now);
        Assert.True(c.IsComplete);
        Assert.Null(c.ChildrenLiveWith); // ignored when there are no children
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public void Children_count_is_zero_to_three_plus(int children)
    {
        var c = ChapterCard.Empty(Guid.NewGuid(), Now);
        Assert.Throws<ArgumentException>(() => c.Set(MaritalStatus.Widowed, children, ChildrenLiveWith.WithMe, LivingArrangement.Alone, null, Relocation.Willing, null, Now));
    }

    [Fact]
    public void Non_negotiables_come_from_the_list_up_to_five()
    {
        var c = ChapterCard.Empty(Guid.NewGuid(), Now);
        Assert.Throws<ArgumentException>(() => c.Set(MaritalStatus.Widowed, 0, null, LivingArrangement.Alone, null, Relocation.Willing, ["must_be_rich"], Now));
        Assert.Throws<ArgumentException>(() => c.Set(MaritalStatus.Widowed, 0, null, LivingArrangement.Alone, null, Relocation.Willing, NonNegotiableCodes.All.Take(6), Now));
    }

    [Fact]
    public void Default_rungs_keep_sensitive_fields_for_the_full_card()
    {
        var c = ChapterCard.Empty(Guid.NewGuid(), Now);
        foreach (var f in new[] { CardFields.ChildrenLiveWith, CardFields.LivingArrangement, CardFields.Obligations, CardFields.NonNegotiables })
        {
            Assert.False(c.Visible(f, Rungs.NameAndPhone));
            Assert.True(c.Visible(f, Rungs.FullCard));
        }

        Assert.True(c.Visible(CardFields.MaritalStatus, Rungs.Card));
    }

    [Fact]
    public void Member_chosen_rungs_are_honoured_but_marital_status_stays_on_the_card()
    {
        var c = ChapterCard.Empty(Guid.NewGuid(), Now);
        c.SetRung(CardFields.Children, Rungs.ClearPhoto, Now);
        Assert.False(c.Visible(CardFields.Children, Rungs.BlurredPhoto));
        Assert.True(c.Visible(CardFields.Children, Rungs.ClearPhoto));
        Assert.Throws<ArgumentException>(() => c.SetRung(CardFields.MaritalStatus, 3, Now));
        Assert.Throws<ArgumentException>(() => c.SetRung("salary", 1, Now));
        Assert.Throws<ArgumentException>(() => c.SetRung(CardFields.Children, 5, Now));
    }

    [Theory]
    [InlineData("Call me on 98765 43210", true)]
    [InlineData("pay to lakshmi@okaxis", true)]
    [InlineData("write to me@example.com", true)]
    [InlineData("find me on Instagram", true)]
    [InlineData("@lakshmi_d on telegram", true)]
    [InlineData("see www.mysite.in", true)]
    [InlineData("IFSC SBIN0001234 please", true)]
    [InlineData("Teacher, mother of two, loves gardening.", false)]
    [InlineData("I have 2 children aged 10 and 14", false)]
    public void Profile_text_rules_catch_contact_and_payment_details(string text, bool rejected)
    {
        Assert.Equal(rejected, ContentRules.Check(text) is not null);
    }

    [Theory]
    [InlineData("Can you send money 5000 for my mother's hospital?", true, ChatAction.Block, "money_request")]
    [InlineData("my gpay is ravi@ybl", true, ChatAction.Block, "money_request")]
    [InlineData("ravi@ybl", true, ChatAction.Block, "payment_details")]
    [InlineData("message me on telegram", true, ChatAction.Block, "off_platform_contact")]
    [InlineData("message me on telegram", false, ChatAction.Allow, null)]
    [InlineData("send money 5000 please", false, ChatAction.Flag, "money_request")]
    [InlineData("I can show you a crypto investment with guaranteed returns", false, ChatAction.Flag, "investment")]
    [InlineData("escort service available", true, ChatAction.Flag, "escort")]
    [InlineData("Namaste, how was your day?", true, ChatAction.Allow, null)]
    public void Chat_rules_block_money_and_handles_in_early_chat_and_flag_scams(string text, bool early, ChatAction action, string? reason)
    {
        var v = ContentRules.CheckChat(text, early);
        Assert.Equal(action, v.Action);
        Assert.Equal(reason, v.Reason);
    }

    [Fact]
    public void City_distances_are_sensible()
    {
        var hyd = Cities.Find("hyderabad")!;
        var vizag = Cities.Find("visakhapatnam")!;
        Assert.InRange(Cities.DistanceKm(hyd, vizag), 500, 650);
        Assert.InRange(Cities.DistanceKm(hyd, Cities.Find("secunderabad")!), 0, 15);
        Assert.Null(Cities.Find("mumbai"));
    }

    [Fact]
    public void Photo_processor_strips_metadata_and_refuses_tiny_or_non_images()
    {
        using var bitmap = new SKBitmap(300, 300);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.Teal);
        using var image = SKImage.FromBitmap(bitmap);
        var png = image.Encode(SKEncodedImageFormat.Png, 100).ToArray();

        var processed = PhotoProcessor.Process(png)!;
        Assert.Equal(0xFF, processed.Clear[0]); // re-encoded as JPEG
        Assert.Equal(300, processed.Width);
        Assert.NotEqual(processed.Clear, processed.Blurred);

        using var tiny = new SKBitmap(50, 50);
        using var tinyImage = SKImage.FromBitmap(tiny);
        Assert.Null(PhotoProcessor.Process(tinyImage.Encode(SKEncodedImageFormat.Png, 100).ToArray()));
        Assert.Null(PhotoProcessor.Process("%PDF-1.4"u8.ToArray()));
    }
}
