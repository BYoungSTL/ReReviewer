using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Interfaces;
using ReReviewer.Application.Services.Base;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Application.Services;

// Проверка новости и обложки и сборка ViewModel; к базе напрямую не обращается (INewsService).
// Права проверяет контроллер: публикуют, правят и удаляют администраторы и модераторы.
public class NewsAppService(INewsService newsService) : INewsAppService
{
    // Как у NewsArticles в базе.
    private const int MaxTitleLength = 200;
    // Текст хранится в nvarchar(max), предел — чтобы статья оставалась статьёй.
    private const int MaxTextLength = 20000;
    private const int MaxPageSize = 100;

    public async Task<PagedViewModel<NewsArticleViewModel>> GetNewsAsync(int page = 1, int pageSize = 10)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var articles = await newsService.GetPageAsync((page - 1) * pageSize, pageSize);
        var totalCount = await newsService.CountAsync();

        return new()
        {
            Items = articles.Select(ToViewModel).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<NewsArticleViewModel> GetArticleAsync(Guid articleId) =>
        ToViewModel(await newsService.GetRequiredAsync(articleId));

    public async Task<NewsArticleViewModel> CreateArticleAsync(NewsArticleFormViewModel article, byte[]? cover)
    {
        var input = ToInput(article);

        return ToViewModel(await newsService.CreateAsync(input, ToCover(cover)));
    }

    public async Task<NewsArticleViewModel> UpdateArticleAsync(Guid articleId, NewsArticleFormViewModel article, byte[]? cover)
    {
        var input = ToInput(article);

        return ToViewModel(await newsService.EditAsync(articleId, input, ToCover(cover), article.RemoveCover));
    }

    public async Task DeleteArticleAsync(Guid articleId) =>
        await newsService.DeleteRequiredAsync(articleId);

    public async Task<NewsCoverViewModel> GetCoverAsync(Guid articleId)
    {
        var cover = await newsService.GetCoverAsync(articleId)
            ?? throw new KeyNotFoundException("Cover not found.");

        return new() { Content = cover.Content, ContentType = cover.ContentType, UpdatedAt = cover.UpdatedAt };
    }

    // Переводы строк приводятся к \n: браузер отправляет из textarea \r\n, и длина иначе выходила бы больше,
    // чем показывает форма. Английский перевод — заголовок и текст вместе: половина перевода на сайте выглядела бы странно.
    private static NewsInput ToInput(NewsArticleFormViewModel article)
    {
        var title = Title(InputValidation.RequiredText(article.Title, "News title"), "News title");
        var text = Text(InputValidation.RequiredText(article.Text, "News text"), "News text");
        var titleEn = InputValidation.OptionalText(article.TitleEn) is { } en ? Title(en, "English news title") : null;
        var textEn = InputValidation.OptionalText(article.TextEn) is { } enText ? Text(enText, "English news text") : null;

        if ((titleEn is null) != (textEn is null))
            throw new ValidationException("English title and text must be filled in together.");

        return new(title, titleEn, text, textEn);
    }

    private static string Title(string value, string fieldName) =>
        InputValidation.MaxLength(value, MaxTitleLength, fieldName);

    private static string Text(string value, string fieldName) =>
        InputValidation.MaxLength(value.ReplaceLineEndings("\n"), MaxTextLength, fieldName);

    private static NewsCoverInput? ToCover(byte[]? content)
    {
        if (content is null)
            return null;
        if (content.Length == 0)
            throw new ValidationException("Cover file is empty.");
        if (content.Length > ImageFile.MaxCoverBytes)
            throw new ValidationException($"Cover must be at most {ImageFile.MaxCoverBytes / 1024} KB.");

        var contentType = ImageFile.DetectContentType(content)
            ?? throw new ValidationException("Cover must be a PNG, JPEG or WebP image.");

        return new(content, contentType);
    }

    private static NewsArticleViewModel ToViewModel(NewsArticle article) =>
        new()
        {
            Id = article.Id,
            Title = article.Title,
            TitleEn = article.TitleEn,
            Text = article.Text,
            TextEn = article.TextEn,
            CreatedAt = article.CreatedAt,
            UpdatedAt = article.UpdatedAt,
            CoverUpdatedAt = article.CoverUpdatedAt
        };
}
