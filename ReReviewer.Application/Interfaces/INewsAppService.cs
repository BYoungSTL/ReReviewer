using ReReviewer.Application.ViewModels;

namespace ReReviewer.Application.Interfaces;

public interface INewsAppService
{
    // Новые сверху.
    public Task<PagedViewModel<NewsArticleViewModel>> GetNewsAsync(int page = 1, int pageSize = 10);
    public Task<NewsArticleViewModel> GetArticleAsync(Guid articleId);

    // cover — байты загруженной картинки, null — без новой обложки.
    public Task<NewsArticleViewModel> CreateArticleAsync(NewsArticleFormViewModel article, byte[]? cover);
    public Task<NewsArticleViewModel> UpdateArticleAsync(Guid articleId, NewsArticleFormViewModel article, byte[]? cover);
    public Task DeleteArticleAsync(Guid articleId);

    public Task<NewsCoverViewModel> GetCoverAsync(Guid articleId);
}
