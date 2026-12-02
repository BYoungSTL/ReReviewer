using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Models;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Data;

[Collection(DatabaseCollection.Name)]
public class NewsServiceTests(DatabaseFixture database)
{
    private static readonly NewsCoverInput Png = new([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1], "image/png");
    private static readonly NewsCoverInput Jpeg = new([0xFF, 0xD8, 0xFF, 2], "image/jpeg");

    [Fact]
    public async Task CreateAsync_SavesArticleWithCover()
    {
        var article = await CreateAsync("Новость", Png);

        await using var db = database.CreateContext();
        var saved = await db.NewsArticles.AsNoTracking().SingleAsync(n => n.Id == article.Id);
        (saved.Title, saved.TitleEn, saved.Text, saved.TextEn, saved.UpdatedAt).ShouldBe(("Новость", "News", "Текст", "Text", (DateTime?)null));
        saved.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
        saved.CreatedAt.ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(-5));
        saved.CoverUpdatedAt.ShouldNotBeNull();

        var cover = await new NewsService(db).GetCoverAsync(article.Id);
        cover!.Content.ShouldBe(Png.Content);
        (cover.ContentType, cover.UpdatedAt).ShouldBe(("image/png", saved.CoverUpdatedAt.Value));
    }

    [Fact]
    public async Task CreateAsync_WithoutCover_HasNoCover()
    {
        var article = await CreateAsync("Без обложки", cover: null);

        article.CoverUpdatedAt.ShouldBeNull();
        await using var db = database.CreateContext();
        (await new NewsService(db).GetCoverAsync(article.Id)).ShouldBeNull();
    }

    // Без нового файла обложка остаётся, новый файл её заменяет, removeCover убирает.
    [Fact]
    public async Task EditAsync_KeepsReplacesOrRemovesCover()
    {
        var article = await CreateAsync("Было", Png);
        var input = new NewsInput("Стало", null, "Новый текст", null);

        var kept = await EditAsync(article.Id, input, cover: null, removeCover: false);
        (kept.Title, kept.TitleEn, kept.Text, kept.TextEn).ShouldBe(("Стало", (string?)null, "Новый текст", (string?)null));
        kept.UpdatedAt.ShouldNotBeNull();
        kept.CoverUpdatedAt.ShouldBe(article.CoverUpdatedAt);
        (await CoverAsync(article.Id))!.ContentType.ShouldBe("image/png");

        var replaced = await EditAsync(article.Id, input, Jpeg, removeCover: true);
        replaced.CoverUpdatedAt.ShouldNotBeNull();
        replaced.CoverUpdatedAt.ShouldNotBe(article.CoverUpdatedAt);
        (await CoverAsync(article.Id))!.Content.ShouldBe(Jpeg.Content);

        var removed = await EditAsync(article.Id, input, cover: null, removeCover: true);
        removed.CoverUpdatedAt.ShouldBeNull();
        (await CoverAsync(article.Id)).ShouldBeNull();

        var added = await EditAsync(article.Id, input, Png, removeCover: false);
        added.CoverUpdatedAt.ShouldNotBeNull();
        (await CoverAsync(article.Id))!.ContentType.ShouldBe("image/png");
    }

    [Fact]
    public async Task EditAsync_UnknownArticle_ThrowsKeyNotFound()
    {
        await using var db = database.CreateContext();

        await Should.ThrowAsync<KeyNotFoundException>(() =>
            new NewsService(db).EditAsync(Guid.NewGuid(), new("Заголовок", null, "Текст", null), null, false));
    }

    [Fact]
    public async Task GetPageAsync_NewestFirst_AndCount()
    {
        await using var db = database.CreateContext();
        var service = new NewsService(db);
        var countBefore = await service.CountAsync();
        var first = await CreateAsync("Первая", null);
        var second = await CreateAsync("Вторая", null);
        var third = await CreateAsync("Третья", null);

        (await service.GetPageAsync(take: 3)).Select(n => n.Id).ShouldBe([third.Id, second.Id, first.Id]);
        (await service.GetPageAsync(skip: 1, take: 1)).Single().Id.ShouldBe(second.Id);
        (await service.CountAsync()).ShouldBe(countBefore + 3);
    }

    [Fact]
    public async Task DeleteAsync_RemovesCoverWithArticle()
    {
        var article = await CreateAsync("Удалить", Png);

        await using (var db = database.CreateContext())
            (await new NewsService(db).DeleteAsync(article.Id)).ShouldBeTrue();

        (await CoverAsync(article.Id)).ShouldBeNull();
        await using var check = database.CreateContext();
        (await check.NewsArticles.AnyAsync(n => n.Id == article.Id)).ShouldBeFalse();
    }

    private async Task<NewsArticle> CreateAsync(string title, NewsCoverInput? cover)
    {
        await using var db = database.CreateContext();

        return await new NewsService(db).CreateAsync(new(title, "News", "Текст", "Text"), cover);
    }

    private async Task<NewsArticle> EditAsync(Guid id, NewsInput input, NewsCoverInput? cover, bool removeCover)
    {
        await using var db = database.CreateContext();

        return await new NewsService(db).EditAsync(id, input, cover, removeCover);
    }

    private async Task<NewsCover?> CoverAsync(Guid id)
    {
        await using var db = database.CreateContext();

        return await new NewsService(db).GetCoverAsync(id);
    }
}
