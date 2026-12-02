using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD.Base;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.CRUD;

// Ошибки: KeyNotFoundException — не найдена запись, ValidationException — некорректные данные,
// UnauthorizedAccessException — попытка изменить чужой отзыв.
public class ReviewService(ReReviewerDbContext context) : BaseService<Review, Guid>(context), IReviewService
{
    // Общая оценка отзыва — от 1 до 10.
    private const byte MinScore = 1;
    private const byte MaxScore = 10;
    private const int MaxPageSize = 100;

    // Оценка по критерию — процент от 0 до 100.
    private const byte MinCriterionScore = 0;
    private const byte MaxCriterionScore = 100;

    // Новых материалов в одном отзыве — не больше этого: отзыв пишут о работе обзорщика, а не каталогизируют её.
    private const int MaxNewMaterials = 5;

    #region Create / Edit / Delete

    public async Task<Review> CreateAsync(Guid userId, Guid reviewerId, ReviewInput input, CancellationToken cancellationToken = default)
    {
        // Новые записи создаются как прокси, чтобы у возвращённого отзыва лениво подгружались
        // Reviewer, User и Criterion; у объекта из обычного new этого не будет.
        var review = Set.CreateProxy(r =>
        {
            r.UserId = userId;
            r.ReviewerId = reviewerId;
            r.Text = input.Text;
            r.Score = input.Score;
            r.Status = ReviewStatus.Pending;
        });

        foreach (var material in await LoadMaterialsAsync(input.MaterialIds, cancellationToken))
            review.Materials.Add(material);

        foreach (var (criterionId, score) in input.CriterionScores)
            review.CriterionScores.Add(CreateScore(criterionId, score));

        foreach (var material in input.NewMaterials ?? [])
            review.MaterialSuggestions.Add(CreateSuggestion(userId, reviewerId, material));

        return await AddAsync(review, cancellationToken);
    }

    // Materials, CriterionScores и MaterialSuggestions подгружаются лениво при первом обращении в Sync-методах.
    public async Task<Review> EditAsync(Guid reviewId, Guid userId, ReviewInput input, CancellationToken cancellationToken = default)
    {
        var review = await GetRequiredAsync(reviewId, cancellationToken);

        if (review.UserId != userId)
            throw new UnauthorizedAccessException("Only the author can edit this review.");

        review.Text = input.Text;
        review.Score = input.Score;
        review.UpdatedAt = DateTime.UtcNow;
        // Изменённый отзыв снова проходит модерацию.
        review.Status = ReviewStatus.Pending;

        await SyncMaterialsAsync(review, input.MaterialIds, cancellationToken);
        SyncCriterionScores(review, input.CriterionScores);
        SyncNewMaterials(review, input.NewMaterials ?? []);
        // Жаловались на прежний текст, а новый всё равно проверит модератор.
        await RemoveReportsAsync(reviewId, cancellationToken);

        await UpdateAsync(review, cancellationToken);

        return review;
    }

    public async Task DeleteOwnAsync(Guid reviewId, Guid userId, CancellationToken cancellationToken = default)
    {
        var review = await GetRequiredAsync(reviewId, cancellationToken);

        if (review.UserId != userId)
            throw new UnauthorizedAccessException("Only the author can delete this review.");

        // Заявки отзыва и жалобы на него база каскадом не удаляет (см. ReReviewerDbContext); созданные из заявок
        // материалы остаются.
        Context.MaterialSuggestions.RemoveRange(review.MaterialSuggestions.ToList());
        await RemoveReportsAsync(reviewId, cancellationToken);
        Set.Remove(review);
        await Context.SaveChangesAsync(cancellationToken);
    }

    // Решение по отзыву — решение и по новым материалам из него, всё одним сохранением: одобренный отзыв создаёт
    // материалы обзорщика и отмечает их в себе, отклонённый отклоняет заявки.
    public async Task SetStatusAsync(Guid reviewId, ReviewStatus status, CancellationToken cancellationToken = default)
    {
        var review = await GetRequiredAsync(reviewId, cancellationToken);
        review.Status = status;
        // Отклонённый отзыв на сайте не виден: жалобы на него решены, откуда бы ни пришло решение.
        if (status == ReviewStatus.Rejected)
            await RemoveReportsAsync(reviewId, cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var suggestion in review.MaterialSuggestions.Where(s => s.Status == RequestStatus.Pending).ToList())
        {
            if (status == ReviewStatus.Published)
            {
                var material = await ApproveSuggestionAsync(suggestion, now, cancellationToken);
                if (review.Materials.All(m => m.Id != material.Id))
                    review.Materials.Add(material);
            }
            else if (status == ReviewStatus.Rejected)
            {
                suggestion.Status = RequestStatus.Rejected;
                suggestion.DecidedAt = now;
            }
        }

        await Context.SaveChangesAsync(cancellationToken);
    }

    // Базовые AddAsync/UpdateAsync тоже доступны через IReviewService, поэтому проверки стоят здесь,
    // а не только в CreateAsync/EditAsync.
    public override async Task<Review> AddAsync(Review entity, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(entity, cancellationToken);
        return await base.AddAsync(entity, cancellationToken);
    }

    public override async Task UpdateAsync(Review entity, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(entity, cancellationToken);
        await base.UpdateAsync(entity, cancellationToken);
    }

    #endregion

    #region Queries

    // Навигации (Materials, CriterionScores, Reviewer) подгружаются лениво: отдельный запрос
    // на каждую навигацию каждого отзыва.
    public async Task<IReadOnlyList<Review>> GetPublishedByReviewerAsync(
        Guid reviewerId, int skip = 0, int take = 20, ContentSort sort = ContentSort.Newest, CancellationToken cancellationToken = default) =>
        await Sorted(PublishedByReviewer(reviewerId).AsNoTracking(), sort)
            .Skip(Math.Max(skip, 0))
            .Take(Math.Clamp(take, 1, MaxPageSize))
            .ToListAsync(cancellationToken);

    public async Task<int> CountPublishedByReviewerAsync(Guid reviewerId, CancellationToken cancellationToken = default) =>
        await PublishedByReviewer(reviewerId).CountAsync(cancellationToken);

    // Публичная страница пользователя: только опубликованные отзывы.
    public async Task<IReadOnlyList<Review>> GetPublishedByUserAsync(
        Guid userId, int skip = 0, int take = 20, ContentSort sort = ContentSort.Newest, CancellationToken cancellationToken = default) =>
        await Sorted(PublishedByUser(userId).AsNoTracking(), sort)
            .Skip(Math.Max(skip, 0))
            .Take(Math.Clamp(take, 1, MaxPageSize))
            .ToListAsync(cancellationToken);

    public async Task<int> CountPublishedByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await PublishedByUser(userId).CountAsync(cancellationToken);

    // Очередь модерации: первым идёт отзыв, который ждёт дольше всех (с момента создания или последней правки).
    public async Task<IReadOnlyList<Review>> GetPendingAsync(int skip = 0, int take = 20, CancellationToken cancellationToken = default) =>
        await Pending()
            .AsNoTracking()
            .OrderBy(r => r.UpdatedAt ?? r.CreatedAt).ThenBy(r => r.Id)
            .Skip(Math.Max(skip, 0))
            .Take(Math.Clamp(take, 1, MaxPageSize))
            .ToListAsync(cancellationToken);

    public async Task<int> CountPendingAsync(CancellationToken cancellationToken = default) =>
        await Pending().CountAsync(cancellationToken);

    public async Task<IReadOnlyList<Review>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);

    // В рейтинг идут только опубликованные отзывы.
    public async Task<ReviewerRating> GetReviewerRatingAsync(Guid reviewerId, CancellationToken cancellationToken = default)
    {
        if (!await Context.Reviewers.AnyAsync(r => r.Id == reviewerId, cancellationToken))
            throw new KeyNotFoundException("Reviewer not found.");

        var published = PublishedByReviewer(reviewerId);

        var reviewCount = await published.CountAsync(cancellationToken);
        double? averageScore = reviewCount == 0
            ? null
            : await published.AverageAsync(r => (double)r.Score, cancellationToken);

        // Критерии обязательны в каждом отзыве, поэтому видны всегда — даже без единой оценки. По названию.
        var scored = await Context.ReviewCriterionScores
            .Where(s => s.Review.ReviewerId == reviewerId && s.Review.Status == ReviewStatus.Published)
            .GroupBy(s => s.CriterionId)
            .Select(g => new { CriterionId = g.Key, Average = g.Average(s => (double)s.Score), Count = g.Count() })
            .ToDictionaryAsync(g => g.CriterionId, cancellationToken);
        var criteria = (await Context.Criteria.OrderBy(c => c.Title).ToListAsync(cancellationToken))
            .Select(c => scored.TryGetValue(c.Id, out var s)
                ? new CriterionRating(c.Id, c.Title, c.TitleEn, s.Average, s.Count)
                : new CriterionRating(c.Id, c.Title, c.TitleEn, null, 0))
            .ToList();

        var countsByScore = await published
            .GroupBy(r => r.Score)
            .Select(g => new { Score = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Score, g => g.Count, cancellationToken);
        var scores = Enumerable.Range(MinScore, MaxScore - MinScore + 1)
            .Select(score => new ScoreCount((byte)score, countsByScore.GetValueOrDefault((byte)score)))
            .ToList();

        return new ReviewerRating(reviewerId, reviewCount, averageScore, criteria, scores);
    }

    // Одним запросом на всех: список обзорщиков показывает рейтинг каждого.
    public async Task<IReadOnlyDictionary<Guid, ReviewerScoreSummary>> GetPublishedSummariesAsync(
        IReadOnlyCollection<Guid>? reviewerIds = null, CancellationToken cancellationToken = default)
    {
        var published = Set.Where(r => r.Status == ReviewStatus.Published);
        if (reviewerIds is not null)
            published = published.Where(r => reviewerIds.Contains(r.ReviewerId));

        return await published
            .GroupBy(r => r.ReviewerId)
            .Select(g => new ReviewerScoreSummary(g.Key, g.Count(), g.Average(r => (double)r.Score)))
            .ToDictionaryAsync(summary => summary.ReviewerId, cancellationToken);
    }

    #endregion

    #region Helpers

    private IQueryable<Review> PublishedByReviewer(Guid reviewerId) =>
        Set.Where(r => r.ReviewerId == reviewerId && r.Status == ReviewStatus.Published);

    private IQueryable<Review> PublishedByUser(Guid userId) =>
        Set.Where(r => r.UserId == userId && r.Status == ReviewStatus.Published);

    private IQueryable<Review> Pending() =>
        Set.Where(r => r.Status == ReviewStatus.Pending);

    // Id в конце — чтобы порядок был однозначным и страницы не повторяли и не теряли отзывы.
    private static IOrderedQueryable<Review> Sorted(IQueryable<Review> reviews, ContentSort sort) =>
        sort switch
        {
            ContentSort.Oldest => reviews.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id),
            ContentSort.Likes => reviews
                .OrderByDescending(r => r.Votes.Count(v => v.Type == VoteType.Like))
                .ThenByDescending(r => r.CreatedAt).ThenBy(r => r.Id),
            _ => reviews.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
        };

    private async Task ValidateAsync(Review review, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(review.Text))
            throw new ValidationException("Review text must not be empty.");

        if (review.Score is < MinScore or > MaxScore)
            throw new ValidationException($"Score must be between {MinScore} and {MaxScore}.");

        if (review.CriterionScores.Any(s => s.Score is < MinCriterionScore or > MaxCriterionScore))
            throw new ValidationException($"Criterion score must be between {MinCriterionScore} and {MaxCriterionScore}.");

        var criterionIds = review.CriterionScores.Select(s => s.CriterionId).ToList();
        if (criterionIds.Distinct().Count() != criterionIds.Count)
            throw new ValidationException("Each criterion can be scored only once.");

        if (await Context.Criteria.CountAsync(c => criterionIds.Contains(c.Id), cancellationToken) != criterionIds.Count)
            throw new KeyNotFoundException("One or more criteria not found.");

        // Все критерии обязательны в каждом отзыве.
        if (await Context.Criteria.AnyAsync(c => !criterionIds.Contains(c.Id), cancellationToken))
            throw new ValidationException("Every criterion must be scored.");

        var reviewer = await Context.Reviewers
            .Where(r => r.Id == review.ReviewerId)
            .Select(r => new { r.UserId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Reviewer not found.");

        // Обзорщик с подтверждённым аккаунтом не оценивает сам себя, иначе мог бы поднять свой рейтинг.
        // Отзыв, написанный до привязки профиля, поэтому тоже не изменить — только удалить.
        if (reviewer.UserId == review.UserId)
            throw new ValidationException("You cannot review your own reviewer profile.");

        if (review.Materials.Any(m => m.ReviewerId != review.ReviewerId))
            throw new ValidationException("A review can only reference materials of the reviewer it is about.");

        await ValidateNewMaterialsAsync(review, cancellationToken);

        var alreadyReviewed = await Set.AnyAsync(
            r => r.UserId == review.UserId && r.ReviewerId == review.ReviewerId && r.Id != review.Id,
            cancellationToken);
        if (alreadyReviewed)
            throw new ValidationException("You have already reviewed this reviewer. Edit your existing review instead.");
    }

    private async Task<List<Material>> LoadMaterialsAsync(IReadOnlyCollection<Guid> materialIds, CancellationToken cancellationToken)
    {
        var ids = materialIds.Distinct().ToList();
        var materials = await Context.Materials
            .Where(m => ids.Contains(m.Id))
            .ToListAsync(cancellationToken);

        if (materials.Count != ids.Count)
            throw new KeyNotFoundException("One or more materials not found.");

        return materials;
    }

    // Коллекции синхронизируются точечно, а не через Clear() и повторное добавление,
    // чтобы не удалять и не вставлять заново строки, которые не изменились.
    private async Task SyncMaterialsAsync(Review review, IReadOnlyCollection<Guid> materialIds, CancellationToken cancellationToken)
    {
        var materials = await LoadMaterialsAsync(materialIds, cancellationToken);

        foreach (var removed in review.Materials.Where(m => !materialIds.Contains(m.Id)).ToList())
            review.Materials.Remove(removed);

        foreach (var added in materials.Where(m => review.Materials.All(x => x.Id != m.Id)).ToList())
            review.Materials.Add(added);
    }

    private void SyncCriterionScores(Review review, IReadOnlyDictionary<int, byte> criterionScores)
    {
        foreach (var removed in review.CriterionScores.Where(s => !criterionScores.ContainsKey(s.CriterionId)).ToList())
            review.CriterionScores.Remove(removed);

        foreach (var (criterionId, score) in criterionScores)
        {
            var existing = review.CriterionScores.FirstOrDefault(s => s.CriterionId == criterionId);
            if (existing is not null)
                existing.Score = score;
            else
                review.CriterionScores.Add(CreateScore(criterionId, score));
        }
    }

    // Те же правила, что у отдельной заявки (MaterialSuggestionService): игра есть, ссылка не занята ни материалом,
    // ни другой ждущей заявкой. Свои ждущие заявки отзыва при правке заменяются, поэтому они не мешают.
    private async Task ValidateNewMaterialsAsync(Review review, CancellationToken cancellationToken)
    {
        var newMaterials = review.MaterialSuggestions.Where(s => s.Status == RequestStatus.Pending).ToList();
        if (newMaterials.Count == 0)
            return;

        if (newMaterials.Count > MaxNewMaterials)
            throw new ValidationException($"A review can add at most {MaxNewMaterials} new materials.");

        var urls = newMaterials.Select(s => s.Url).ToList();
        if (urls.Distinct(StringComparer.OrdinalIgnoreCase).Count() != urls.Count)
            throw new ValidationException("Each new material must have its own link.");

        var gameIds = newMaterials.Select(s => s.GameId).Distinct().ToList();
        if (await Context.Games.CountAsync(g => gameIds.Contains(g.Id), cancellationToken) != gameIds.Count)
            throw new KeyNotFoundException("Game not found.");

        if (await Context.Materials.AnyAsync(m => urls.Contains(m.Url), cancellationToken))
            throw new ValidationException("A material with this link already exists.");

        var suggestedElsewhere = await Context.MaterialSuggestions.AnyAsync(
            s => s.Status == RequestStatus.Pending && urls.Contains(s.Url) && s.ReviewId != review.Id,
            cancellationToken);
        if (suggestedElsewhere)
            throw new ValidationException("This material has already been suggested and is waiting for moderation.");
    }

    // Новые материалы отзыва задаются списком целиком: неодобренные заявки (ждущие или отклонённые вместе с прошлой
    // версией отзыва) заменяются присланными. Одобренные остаются: их материалы уже у обзорщика, а в отзыве их
    // отмечают через MaterialIds. Заявку удаляем явно: просто убранная из коллекции стала бы отдельной (ReviewId = null).
    private void SyncNewMaterials(Review review, IReadOnlyList<NewMaterialInput> newMaterials)
    {
        foreach (var replaced in review.MaterialSuggestions.Where(s => s.Status != RequestStatus.Approved).ToList())
        {
            review.MaterialSuggestions.Remove(replaced);
            Context.MaterialSuggestions.Remove(replaced);
        }

        foreach (var material in newMaterials)
            review.MaterialSuggestions.Add(CreateSuggestion(review.UserId, review.ReviewerId, material));
    }

    private MaterialSuggestion CreateSuggestion(Guid userId, Guid reviewerId, NewMaterialInput material) =>
        Context.CreateProxy<MaterialSuggestion>(s =>
        {
            s.UserId = userId;
            s.ReviewerId = reviewerId;
            s.GameId = material.GameId;
            s.Title = material.Title;
            s.Url = material.Url;
            s.Format = material.Format;
            s.PublishedAt = material.PublishedAt;
            s.Status = RequestStatus.Pending;
        });

    // Пока отзыв ждал, материал с этой ссылкой мог появиться (его добавил модератор или одобрили другую заявку).
    // Если он этого же обзорщика, отзыв просто отмечает его; материал чужого обзорщика — ошибка.
    private async Task<Material> ApproveSuggestionAsync(MaterialSuggestion suggestion, DateTime now, CancellationToken cancellationToken)
    {
        var material = await Context.Materials.FirstOrDefaultAsync(m => m.Url == suggestion.Url, cancellationToken);
        if (material is not null && material.ReviewerId != suggestion.ReviewerId)
            throw new ValidationException("A material with this link already exists.");

        if (material is null)
        {
            material = Context.CreateProxy<Material>(m =>
            {
                m.ReviewerId = suggestion.ReviewerId;
                m.GameId = suggestion.GameId;
                m.Title = suggestion.Title;
                m.Url = suggestion.Url;
                m.Format = suggestion.Format;
                m.PublishedAt = suggestion.PublishedAt;
            });
            Context.Materials.Add(material);
        }

        suggestion.Status = RequestStatus.Approved;
        suggestion.DecidedAt = now;
        suggestion.MaterialId = material.Id;

        return material;
    }

    private async Task RemoveReportsAsync(Guid reviewId, CancellationToken cancellationToken) =>
        Context.Reports.RemoveRange(await Context.Reports.Where(r => r.ReviewId == reviewId).ToListAsync(cancellationToken));

    private ReviewCriterionScore CreateScore(int criterionId, byte score) =>
        Context.CreateProxy<ReviewCriterionScore>(s =>
        {
            s.CriterionId = criterionId;
            s.Score = score;
        });

    #endregion
}