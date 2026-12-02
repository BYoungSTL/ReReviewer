using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD.Base;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.CRUD;

// Подача жалоб и очередь. Само нарушение убирают сервисы отзывов, комментариев и пользователей, и они же снимают жалобы
// вместе с ним (см. Report).
public class ReportService(ReReviewerDbContext context)
    : BaseService<Report, Guid>(context), IReportService
{
    private const int MaxPageSize = 100;

    public async Task CreateAsync(
        Guid reporterId, ReportTarget target, Guid targetId, ReportReason reason, string? text, CancellationToken cancellationToken = default)
    {
        if (await GetOwnerAsync(target, targetId, cancellationToken) == reporterId)
            throw new ValidationException("You cannot report your own content.");
        if (await Of(target, targetId).AnyAsync(r => r.ReporterId == reporterId, cancellationToken))
            throw new ValidationException("You have already reported this.");

        await AddAsync(
            new Report
            {
                ReporterId = reporterId,
                ReviewId = target == ReportTarget.Review ? targetId : null,
                CommentId = target == ReportTarget.Comment ? targetId : null,
                AvatarUserId = target == ReportTarget.Avatar ? targetId : null,
                Reason = reason,
                Text = text
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<ReportedItem>> GetQueueAsync(int skip = 0, int take = 20, CancellationToken cancellationToken = default)
    {
        var groups = await Pending()
            .GroupBy(r => new { r.ReviewId, r.CommentId, r.AvatarUserId })
            .Select(g => new { g.Key.ReviewId, g.Key.CommentId, g.Key.AvatarUserId, Count = g.Count(), First = g.Min(r => r.CreatedAt) })
            .OrderByDescending(g => g.Count).ThenBy(g => g.First).ThenBy(g => g.ReviewId).ThenBy(g => g.CommentId).ThenBy(g => g.AvatarUserId)
            .Skip(Math.Max(skip, 0))
            .Take(Math.Clamp(take, 1, MaxPageSize))
            .ToListAsync(cancellationToken);

        var reviewIds = groups.Where(g => g.ReviewId != null).Select(g => g.ReviewId).ToList();
        var commentIds = groups.Where(g => g.CommentId != null).Select(g => g.CommentId).ToList();
        var userIds = groups.Where(g => g.AvatarUserId != null).Select(g => g.AvatarUserId).ToList();

        // Всё нужное — одной проекцией по столбцам: ленивая загрузка делала бы по несколько запросов на каждую жалобу.
        var reported = Pending()
            .Where(r => reviewIds.Contains(r.ReviewId) || commentIds.Contains(r.CommentId) || userIds.Contains(r.AvatarUserId));
        var query =
            from r in reported
            let authorId = r.Review != null ? r.Review.UserId : r.Comment != null ? r.Comment.UserId : r.AvatarUserId
            let reviewerId = r.Review != null ? r.Review.ReviewerId : r.Comment != null ? (Guid?)r.Comment.Review.ReviewerId : null
            join author in Context.Users on authorId equals (Guid?)author.Id into authors
            from author in authors.DefaultIfEmpty()
            join reviewer in Context.Reviewers on reviewerId equals (Guid?)reviewer.Id into reviewers
            from reviewer in reviewers.DefaultIfEmpty()
            orderby r.CreatedAt, r.Id
            select new
            {
                r.ReviewId,
                r.CommentId,
                r.AvatarUserId,
                AuthorId = authorId,
                AuthorName = author.Reviewer != null ? author.Reviewer.FullName : author.Name,
                AuthorReviewerId = author.Reviewer != null ? (Guid?)author.Reviewer.Id : null,
                author.AvatarUpdatedAt,
                ReviewerId = reviewerId,
                ReviewerName = reviewer.FullName,
                TargetText = r.Review != null ? r.Review!.Text : r.Comment != null ? r.Comment!.Text : null,
                Report = new ReportDetails(
                    r.Id, r.Reason, r.Text, r.Reporter.Reviewer != null ? r.Reporter.Reviewer!.FullName : r.Reporter.Name, r.CreatedAt)
            };
        var rows = await query.ToListAsync(cancellationToken);
        var byTarget = rows.ToLookup(r => (r.ReviewId, r.CommentId, r.AvatarUserId));

        // Между двумя запросами жалобы могли решить: пустых строк в очереди не бывает.
        return groups
            .Select(g => (g.ReviewId, g.CommentId, g.AvatarUserId))
            .Where(byTarget.Contains)
            .Select(key =>
            {
                var reports = byTarget[key].ToList();
                var first = reports[0];
                var (target, targetId) = TargetOf(key.ReviewId, key.CommentId, key.AvatarUserId);

                return new ReportedItem(
                    first.Report.Id,
                    target,
                    targetId,
                    first.AuthorId,
                    first.AuthorName,
                    first.AuthorReviewerId,
                    first.AvatarUpdatedAt,
                    first.ReviewerId,
                    first.ReviewerName,
                    first.TargetText,
                    reports.Select(r => r.Report).ToList());
            })
            .ToList();
    }

    public async Task<int> CountQueueAsync(CancellationToken cancellationToken = default) =>
        await Pending()
            .Select(r => new { r.ReviewId, r.CommentId, r.AvatarUserId })
            .Distinct()
            .CountAsync(cancellationToken);

    public async Task<(ReportTarget Target, Guid TargetId)> GetPendingTargetAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        var report = await Pending()
            .Where(r => r.Id == reportId)
            .Select(r => new { r.ReviewId, r.CommentId, r.AvatarUserId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Report not found.");

        return TargetOf(report.ReviewId, report.CommentId, report.AvatarUserId);
    }

    public async Task DismissAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        var (target, targetId) = await GetPendingTargetAsync(reportId, cancellationToken);
        var now = DateTime.UtcNow;

        foreach (var report in await Of(target, targetId).Where(r => r.DismissedAt == null).ToListAsync(cancellationToken))
            report.DismissedAt = now;

        await Context.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Report> Pending() =>
        Set.Where(r => r.DismissedAt == null);

    private IQueryable<Report> Of(ReportTarget target, Guid targetId) =>
        target switch
        {
            ReportTarget.Review => Set.Where(r => r.ReviewId == targetId),
            ReportTarget.Comment => Set.Where(r => r.CommentId == targetId),
            _ => Set.Where(r => r.AvatarUserId == targetId)
        };

    // Чей отзыв, комментарий или аватарка. Жалуются только на то, что видно на сайте, — остального как будто нет.
    private async Task<Guid?> GetOwnerAsync(ReportTarget target, Guid targetId, CancellationToken cancellationToken)
    {
        var owner = target switch
        {
            ReportTarget.Review => Context.Reviews
                .Where(r => r.Id == targetId && r.Status == ReviewStatus.Published)
                .Select(r => (Guid?)r.UserId),
            ReportTarget.Comment => Context.ReviewComments
                .Where(c => c.Id == targetId && c.DeletedAt == null && c.Review.Status == ReviewStatus.Published)
                .Select(c => c.UserId),
            _ => Context.Users
                .Where(u => u.Id == targetId && u.AvatarUpdatedAt != null)
                .Select(u => (Guid?)u.Id)
        };

        return await owner.FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"{target} not found.");
    }

    private static (ReportTarget Target, Guid TargetId) TargetOf(Guid? reviewId, Guid? commentId, Guid? avatarUserId) =>
        (reviewId, commentId, avatarUserId) switch
        {
            ({ } id, _, _) => (ReportTarget.Review, id),
            (_, { } id, _) => (ReportTarget.Comment, id),
            (_, _, { } id) => (ReportTarget.Avatar, id),
            _ => throw new InvalidOperationException("The report has no target.")
        };
}
