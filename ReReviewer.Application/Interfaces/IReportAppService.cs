using ReReviewer.Application.ViewModels;

namespace ReReviewer.Application.Interfaces;

public interface IReportAppService
{
    public Task ReportAsync(Guid userId, NewReportViewModel report);
    public Task<PagedViewModel<ReportedItemViewModel>> GetModerationQueueAsync(int page = 1, int pageSize = 20);

    // approve — нарушение есть: отзыв снимается с публикации, комментарий или аватарка удаляются. Иначе жалобы отклоняются.
    // Решение — сразу по всем жалобам на то же самое.
    public Task ModerateAsync(Guid reportId, Guid moderatorId, bool approve);
}
