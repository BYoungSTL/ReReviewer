using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Services;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.UnitTests.Services;

// Проверка новости и обложки до обращения к INewsService.
public class NewsAppServiceTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private readonly INewsService _news = Substitute.For<INewsService>();
    private readonly NewsAppService _service;

    public NewsAppServiceTests()
    {
        _service = new NewsAppService(_news);
        _news.CreateAsync(default!, default).ReturnsForAnyArgs(call => Article(call.Arg<NewsInput>()));
        _news.EditAsync(default, default!, default, default).ReturnsForAnyArgs(call => Article(call.Arg<NewsInput>()));
    }

    // Пробелы по краям убираются, переводы строк из textarea (\r\n) становятся \n.
    [Fact]
    public async Task CreateArticleAsync_TrimsAndNormalizesLineEndings()
    {
        await _service.CreateArticleAsync(Form(title: "  Новость  ", text: "Абзац 1\r\n\r\nАбзац 2  ", titleEn: " ", textEn: null), cover: null);

        await _news.Received(1).CreateAsync(new NewsInput("Новость", null, "Абзац 1\n\nАбзац 2", null), null, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, "Текст", null, null, "News title must not be empty.")]
    [InlineData("Заголовок", "  ", null, null, "News text must not be empty.")]
    [InlineData("Заголовок", "Текст", "Title", null, "English title and text must be filled in together.")]
    [InlineData("Заголовок", "Текст", null, "Text", "English title and text must be filled in together.")]
    public async Task CreateArticleAsync_InvalidForm_Throws_WithoutSaving(string? title, string? text, string? titleEn, string? textEn, string message)
    {
        (await Should.ThrowAsync<ValidationException>(() => _service.CreateArticleAsync(Form(title, text, titleEn, textEn), null)))
            .Message.ShouldBe(message);

        await _news.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
    }

    // \r\n считается одним символом: предел тот же, что показывает форма.
    [Fact]
    public async Task Lengths_AreLimited()
    {
        var text = new string('a', 19998) + "\r\n";

        await _service.CreateArticleAsync(Form("Заголовок", text + "b", null, null), null);
        (await Should.ThrowAsync<ValidationException>(() => _service.CreateArticleAsync(Form(new string('x', 201), "Текст", null, null), null)))
            .Message.ShouldBe("News title must be at most 200 characters long.");
        (await Should.ThrowAsync<ValidationException>(() => _service.CreateArticleAsync(Form("Заголовок", text + "bb", null, null), null)))
            .Message.ShouldBe("News text must be at most 20000 characters long.");
        (await Should.ThrowAsync<ValidationException>(() => _service.CreateArticleAsync(Form("Заголовок", "Текст", new string('x', 201), "Text"), null)))
            .Message.ShouldBe("English news title must be at most 200 characters long.");
    }

    [Fact]
    public async Task CreateArticleAsync_Cover_DetectsTypeFromContent()
    {
        await _service.CreateArticleAsync(Form("Заголовок", "Текст", "Title", "Text"), Png);

        await _news.Received(1).CreateAsync(
            new NewsInput("Заголовок", "Title", "Текст", "Text"),
            Arg.Is<NewsCoverInput>(c => c.ContentType == "image/png" && c.Content == Png),
            Arg.Any<CancellationToken>());
    }

    public static TheoryData<byte[], string> InvalidCovers() =>
        new()
        {
            { [], "Cover file is empty." },
            { new byte[1024 * 1024 + 1], "Cover must be at most 1024 KB." },
            { "GIF89a"u8.ToArray(), "Cover must be a PNG, JPEG or WebP image." }
        };

    [Theory]
    [MemberData(nameof(InvalidCovers))]
    public async Task InvalidCover_Throws_WithoutSaving(byte[] cover, string message)
    {
        (await Should.ThrowAsync<ValidationException>(() => _service.CreateArticleAsync(Form("Заголовок", "Текст", null, null), cover)))
            .Message.ShouldBe(message);
        (await Should.ThrowAsync<ValidationException>(() => _service.UpdateArticleAsync(Guid.NewGuid(), Form("Заголовок", "Текст", null, null), cover)))
            .Message.ShouldBe(message);

        await _news.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
        await _news.DidNotReceiveWithAnyArgs().EditAsync(default, default!, default, default);
    }

    [Fact]
    public async Task UpdateArticleAsync_PassesRemoveCover()
    {
        var id = Guid.NewGuid();
        var form = Form("Заголовок", "Текст", null, null);
        form.RemoveCover = true;

        await _service.UpdateArticleAsync(id, form, cover: null);

        await _news.Received(1).EditAsync(id, new NewsInput("Заголовок", null, "Текст", null), null, true, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, 1000, 0, 100, 1, 100)]
    [InlineData(3, 10, 20, 10, 3, 10)]
    public async Task GetNewsAsync_NormalizesPaging(int page, int pageSize, int skip, int take, int expectedPage, int expectedSize)
    {
        _news.GetPageAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<NewsArticle>)[]);
        _news.CountAsync(Arg.Any<CancellationToken>()).Returns(42);

        var result = await _service.GetNewsAsync(page, pageSize);

        (result.Page, result.PageSize, result.TotalCount).ShouldBe((expectedPage, expectedSize, 42));
        await _news.Received(1).GetPageAsync(skip, take, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCoverAsync_Missing_ThrowsKeyNotFound()
    {
        _news.GetCoverAsync(default).ReturnsForAnyArgs((NewsCover?)null);

        (await Should.ThrowAsync<KeyNotFoundException>(() => _service.GetCoverAsync(Guid.NewGuid()))).Message.ShouldBe("Cover not found.");
    }

    private static NewsArticleFormViewModel Form(string? title, string? text, string? titleEn, string? textEn) =>
        new() { Title = title, Text = text, TitleEn = titleEn, TextEn = textEn };

    private static NewsArticle Article(NewsInput input) =>
        new() { Id = Guid.NewGuid(), Title = input.Title, TitleEn = input.TitleEn, Text = input.Text, TextEn = input.TextEn };
}
