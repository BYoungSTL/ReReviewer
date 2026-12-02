using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReReviewer.Application.Interfaces;
using ReReviewer.Application.ViewModels;
using ReReviewer.Controllers.Base;
using ReReviewer.Security;

namespace ReReviewer.Controllers;

// Новости сайта. Читать может кто угодно, публиковать, править и удалять — администратор или модератор.
// Новость отправляется формой multipart/form-data: тексты и необязательная картинка обложки (cover) одним запросом,
// чтобы новость не сохранилась без обложки, если с картинкой что-то не так.
[Authorize(Roles = RoleNames.Staff)]
public class NewsController(INewsAppService newsAppService) : BaseController
{
    // Обложка до 1 МБ и тексты новости.
    private const int MaxRequestBytes = 2 * 1024 * 1024;

    // Новые сверху.
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<PagedViewModel<NewsArticleViewModel>>> GetAll(int page = 1, int pageSize = 10) =>
        await newsAppService.GetNewsAsync(page, pageSize);

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NewsArticleViewModel>> Get(Guid id) =>
        await newsAppService.GetArticleAsync(id);

    // Обложка — PNG, JPEG или WebP до 1 МБ, тип определяется по содержимому файла.
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [ProducesResponseType<NewsArticleViewModel>(StatusCodes.Status201Created)]
    public async Task<ActionResult<NewsArticleViewModel>> Create([FromForm] NewsArticleFormViewModel article, IFormFile? cover)
    {
        var created = await newsAppService.CreateArticleAsync(article, await ReadAsync(cover));

        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    // Без нового файла обложка остаётся прежней, если в форме нет removeCover=true.
    [HttpPut("{id:guid}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<NewsArticleViewModel>> Update(Guid id, [FromForm] NewsArticleFormViewModel article, IFormFile? cover) =>
        await newsAppService.UpdateArticleAsync(id, article, await ReadAsync(cover));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await newsAppService.DeleteArticleAsync(id);

        return NoContent();
    }

    // Как аватарка: сайт добавляет к адресу версию (?v=), поэтому картинку можно кэшировать надолго.
    // nosniff и пустой CSP — чтобы картинку нельзя было открыть как страницу.
    [AllowAnonymous]
    [HttpGet("{id:guid}/cover")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/png", "image/jpeg", "image/webp")]
    public async Task<IActionResult> GetCover(Guid id)
    {
        var cover = await newsAppService.GetCoverAsync(id);

        Response.Headers.CacheControl = "public, max-age=86400";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'";

        return File(cover.Content, cover.ContentType);
    }

    private static async Task<byte[]?> ReadAsync(IFormFile? file)
    {
        if (file is null)
            return null;

        using var content = new MemoryStream();
        await file.CopyToAsync(content);

        return content.ToArray();
    }
}
