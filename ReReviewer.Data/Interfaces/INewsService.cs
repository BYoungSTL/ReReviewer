using ReReviewer.Data.Entities;
using ReReviewer.Data.Interfaces.Base;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.Interfaces;

public interface INewsService : IBaseService<NewsArticle, Guid>
{
    // Новые сверху.
    public Task<IReadOnlyList<NewsArticle>> GetPageAsync(int skip = 0, int take = 20, CancellationToken cancellationToken = default);
    public Task<int> CountAsync(CancellationToken cancellationToken = default);

    // Новость вместе с обложкой — одним сохранением.
    public Task<NewsArticle> CreateAsync(NewsInput input, NewsCoverInput? cover, CancellationToken cancellationToken = default);

    // cover — новая обложка вместо прежней. Без неё removeCover убирает прежнюю, иначе она остаётся.
    public Task<NewsArticle> EditAsync(
        Guid id, NewsInput input, NewsCoverInput? cover, bool removeCover, CancellationToken cancellationToken = default);

    public Task<NewsCover?> GetCoverAsync(Guid id, CancellationToken cancellationToken = default);
}
