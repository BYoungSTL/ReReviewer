using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces.Base;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.Interfaces;

public interface IReportService : IBaseService<Report, Guid>
{
    public Task CreateAsync(
        Guid reporterId, ReportTarget target, Guid targetId, ReportReason reason, string? text, CancellationToken cancellationToken = default);

    // Очередь модерации: первым идёт то, на что больше жалоб, при равенстве — то, что ждёт дольше.
    public Task<IReadOnlyList<ReportedItem>> GetQueueAsync(int skip = 0, int take = 20, CancellationToken cancellationToken = default);
    public Task<int> CountQueueAsync(CancellationToken cancellationToken = default);

    // На что жалоба, если она ещё ждёт решения; иначе KeyNotFoundException.
    public Task<(ReportTarget Target, Guid TargetId)> GetPendingTargetAsync(Guid reportId, CancellationToken cancellationToken = default);

    // Отклоняет эту и остальные ждущие жалобы на то же самое.
    public Task DismissAsync(Guid reportId, CancellationToken cancellationToken = default);
}
