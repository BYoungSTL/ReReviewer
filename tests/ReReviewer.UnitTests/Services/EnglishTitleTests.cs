using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Services;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Interfaces;

namespace ReReviewer.UnitTests.Services;

// Название на английском у знака и критерия: необязательное, обрезается, пустое — как отсутствующее.
public class EnglishTitleTests
{
    private readonly IBadgeService _badges = Substitute.For<IBadgeService>();
    private readonly ICriterionService _criteria = Substitute.For<ICriterionService>();

    public EnglishTitleTests()
    {
        _badges.AddAsync(Arg.Any<Badge>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<Badge>());
        _criteria.AddAsync(Arg.Any<Criterion>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<Criterion>());
    }

    [Theory]
    [InlineData("  Spoiler-free ", "Spoiler-free")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task SaveBadgeAsync_TrimsEnglishTitle(string? titleEn, string? expected)
    {
        var badge = new BadgeViewModel { Title = "Без спойлеров", TitleEn = titleEn };

        await new BadgeAppService(_badges).SaveBadgeAsync(badge);

        badge.TitleEn.ShouldBe(expected);
        await _badges.Received(1).AddAsync(Arg.Is<Badge>(b => b.Title == "Без спойлеров" && b.TitleEn == expected), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("  Objectivity ", "Objectivity")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task SaveCriterionAsync_TrimsEnglishTitle(string? titleEn, string? expected)
    {
        var criterion = new CriterionViewModel { Title = "Объективность", TitleEn = titleEn };

        await new CriterionAppService(_criteria).SaveCriterionAsync(criterion);

        criterion.TitleEn.ShouldBe(expected);
        await _criteria.Received(1).AddAsync(Arg.Is<Criterion>(c => c.Title == "Объективность" && c.TitleEn == expected), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_TooLongEnglishTitle_ThrowsBeforeSaving()
    {
        var tooLong = new string('x', 251);

        var badge = await Should.ThrowAsync<ValidationException>(
            () => new BadgeAppService(_badges).SaveBadgeAsync(new() { Title = "Знак", TitleEn = tooLong }));
        var criterion = await Should.ThrowAsync<ValidationException>(
            () => new CriterionAppService(_criteria).SaveCriterionAsync(new() { Title = "Критерий", TitleEn = tooLong }));

        badge.Message.ShouldBe("Badge English title must be at most 250 characters long.");
        criterion.Message.ShouldBe("Criterion English title must be at most 250 characters long.");
        await _badges.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _criteria.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
