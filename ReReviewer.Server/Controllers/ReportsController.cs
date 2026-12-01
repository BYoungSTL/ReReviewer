using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReReviewer.Application.Interfaces;
using ReReviewer.Application.ViewModels;
using ReReviewer.Controllers.Base;
using ReReviewer.Security;

namespace ReReviewer.Controllers;

// Жалобы на отзывы, комментарии и аватарки: жалуется вошедший (автор — всегда из токена), решают модераторы.
// Решение по одной жалобе — решение по всем ждущим жалобам на то же самое.
[Authorize]
public class ReportsController(IReportAppService reportAppService) : BaseController
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Create(NewReportViewModel report)
    {
        await reportAppService.ReportAsync(CurrentUserId, report);

        return NoContent();
    }

    // Очередь: первым — то, на что больше жалоб.
    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet("moderation")]
    public async Task<ActionResult<PagedViewModel<ReportedItemViewModel>>> GetModerationQueue(int page = 1, int pageSize = 20) =>
        await reportAppService.GetModerationQueueAsync(page, pageSize);

    // Нарушение есть: отзыв снимается с публикации, комментарий или аватарка удаляются.
    [Authorize(Roles = RoleNames.Staff)]
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Approve(Guid id)
    {
        await reportAppService.ModerateAsync(id, CurrentUserId, approve: true);

        return NoContent();
    }

    // Нарушения нет: жалобы отклоняются, и пожаловавшиеся не смогут подать их снова.
    [Authorize(Roles = RoleNames.Staff)]
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reject(Guid id)
    {
        await reportAppService.ModerateAsync(id, CurrentUserId, approve: false);

        return NoContent();
    }
}
