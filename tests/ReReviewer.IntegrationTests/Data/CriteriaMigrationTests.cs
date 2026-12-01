using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Data;

// Миграции RequireGeneralCriteriaAsPercent и RemoveOptionalCriteria на данных: своя база, сначала схема до них,
// потом обе миграции.
public sealed class CriteriaMigrationTests : IAsyncLifetime
{
    private const string BeforePercent = "20261109162354_AddReviewerAboutAndLinks";

    // Только ради строки подключения и удаления базы: миграции здесь применяются вручную, а не в InitializeAsync фикстуры.
    private readonly DatabaseFixture _database = new();

    public ValueTask InitializeAsync() =>
        ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() =>
        await _database.DisposeAsync();

    [Fact]
    public async Task Migrations_ConvertScoresToPercent_FillMissingCriteria_AndRemoveGenreCriteria()
    {
        Guid reviewId;
        int scored, missing;
        await using (var db = _database.CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(BeforePercent);

            var user = new User { Name = "user", Email = "migration@test.local", PasswordHash = "x" };
            var reviewer = new Reviewer { FullName = "Reviewer" };
            var review = new Review { User = user, Reviewer = reviewer, Text = "Text", Score = 7, Status = ReviewStatus.Published };
            db.AddRange(user, reviewer, review);
            await db.SaveChangesAsync();

            // Критерии — прямым SQL по старой схеме: у сущности уже нет жанра, зато есть TitleEn, которого в базе ещё нет.
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO Criteria (Title) VALUES (N'Scored general');
                INSERT INTO ReviewCriterionScores (ReviewId, CriterionId, Score) VALUES ({review.Id}, SCOPE_IDENTITY(), 9);
                INSERT INTO Criteria (Title) VALUES (N'Missing general');
                INSERT INTO Genres (Title) VALUES (N'Genre');
                INSERT INTO Criteria (Title, GenreId) VALUES (N'Genre criterion', SCOPE_IDENTITY());
                INSERT INTO ReviewCriterionScores (ReviewId, CriterionId, Score) VALUES ({review.Id}, SCOPE_IDENTITY(), 8);
                """);

            reviewId = review.Id;
            scored = await db.Criteria.Where(c => c.Title == "Scored general").Select(c => c.Id).SingleAsync();
            missing = await db.Criteria.Where(c => c.Title == "Missing general").Select(c => c.Id).SingleAsync();
        }

        await using (var db = _database.CreateContext())
            await db.Database.MigrateAsync();

        await using var check = _database.CreateContext();
        var scores = await check.ReviewCriterionScores
            .Where(s => s.ReviewId == reviewId)
            .ToDictionaryAsync(s => s.CriterionId, s => s.Score);

        scores.ShouldBe(new Dictionary<int, byte> { [scored] = 90, [missing] = 70 }, ignoreOrder: true);
        (await check.Criteria.Select(c => c.Title).ToListAsync()).ShouldBe(["Scored general", "Missing general"], ignoreOrder: true);
    }
}
