using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Data;

// Миграция AddEnglishTitles на данных: своя база, сначала схема до неё. Знаки и критерии вставляются прямым SQL:
// модель уже знает столбец TitleEn, которого в старой схеме нет.
public sealed class EnglishTitlesMigrationTests : IAsyncLifetime
{
    private const string BeforeEnglishTitles = "20261125202857_AddReviewToMaterialSuggestions";

    private readonly DatabaseFixture _database = new();

    public ValueTask InitializeAsync() =>
        ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() =>
        await _database.DisposeAsync();

    [Fact]
    public async Task Migration_TranslatesKnownTitles_AndLeavesOthersWithoutTranslation()
    {
        await using (var db = _database.CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(BeforeEnglishTitles);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO Badges (Title) VALUES (N'Объективный'), (N'Глубокий разбор'), (N'Без спойлеров'), (N'Ветеран индустрии'), (N'Свой знак');
                INSERT INTO Criteria (Title) VALUES (N'Объективность'), (N'Глубина анализа'), (N'Подача'), (N'Знание игры'), (N'Свой критерий');
                """);
        }

        await using (var db = _database.CreateContext())
            await db.Database.MigrateAsync();

        await using var check = _database.CreateContext();
        (await check.Badges.ToDictionaryAsync(b => b.Title, b => b.TitleEn)).ShouldBe(new Dictionary<string, string?>
        {
            ["Объективный"] = "Unbiased",
            ["Глубокий разбор"] = "In-depth analysis",
            ["Без спойлеров"] = "Spoiler-free",
            ["Ветеран индустрии"] = "Industry veteran",
            ["Свой знак"] = null
        }, ignoreOrder: true);
        (await check.Criteria.ToDictionaryAsync(c => c.Title, c => c.TitleEn)).ShouldBe(new Dictionary<string, string?>
        {
            ["Объективность"] = "Objectivity",
            ["Глубина анализа"] = "Depth of analysis",
            ["Подача"] = "Presentation",
            ["Знание игры"] = "Game knowledge",
            ["Свой критерий"] = null
        }, ignoreOrder: true);
    }
}
