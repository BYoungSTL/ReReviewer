using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD.Base;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.CRUD;

// Новости сайта. Ввод проверяет NewsAppService; обложка удаляется вместе с новостью каскадом.
public class NewsService(ReReviewerDbContext context) : BaseService<NewsArticle, Guid>(context), INewsService
{
    private const int MaxPageSize = 100;

    public async Task<IReadOnlyList<NewsArticle>> GetPageAsync(int skip = 0, int take = 20, CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id)
            .Skip(Math.Max(skip, 0))
            .Take(Math.Clamp(take, 1, MaxPageSize))
            .ToListAsync(cancellationToken);

    public async Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        await Set.CountAsync(cancellationToken);

    public async Task<NewsArticle> CreateAsync(NewsInput input, NewsCoverInput? cover, CancellationToken cancellationToken = default)
    {
        var article = new NewsArticle();
        Apply(article, input);
        // Id новости создаётся здесь, и обложка получает тот же Id.
        Set.Add(article);
        if (cover is not null)
            await SetCoverAsync(article, cover, cancellationToken);

        await Context.SaveChangesAsync(cancellationToken);

        return article;
    }

    public async Task<NewsArticle> EditAsync(
        Guid id, NewsInput input, NewsCoverInput? cover, bool removeCover, CancellationToken cancellationToken = default)
    {
        var article = await GetRequiredAsync(id, cancellationToken);
        Apply(article, input);
        article.UpdatedAt = DateTime.UtcNow;

        if (cover is not null)
            await SetCoverAsync(article, cover, cancellationToken);
        else if (removeCover)
        {
            if (await Context.NewsCovers.FindAsync([id], cancellationToken) is { } current)
                Context.NewsCovers.Remove(current);
            article.CoverUpdatedAt = null;
        }

        await Context.SaveChangesAsync(cancellationToken);

        return article;
    }

    public async Task<NewsCover?> GetCoverAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Context.NewsCovers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    private static void Apply(NewsArticle article, NewsInput input)
    {
        article.Title = input.Title;
        article.TitleEn = input.TitleEn;
        article.Text = input.Text;
        article.TextEn = input.TextEn;
    }

    private async Task SetCoverAsync(NewsArticle article, NewsCoverInput cover, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var current = await Context.NewsCovers.FindAsync([article.Id], cancellationToken);

        if (current is null)
            Context.NewsCovers.Add(new NewsCover { Id = article.Id, Content = cover.Content, ContentType = cover.ContentType, UpdatedAt = now });
        else
        {
            current.Content = cover.Content;
            current.ContentType = cover.ContentType;
            current.UpdatedAt = now;
        }

        article.CoverUpdatedAt = now;
    }
}
