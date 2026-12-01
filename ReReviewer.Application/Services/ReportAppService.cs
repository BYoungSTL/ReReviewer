using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Interfaces;
using ReReviewer.Application.Services.Base;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Application.Services;

// Здесь — проверка ввода и сборка ViewModel. Что можно обжаловать, проверяет IReportService, а само нарушение убирают
// сервисы отзывов, комментариев и пользователей: они же снимают жалобы вместе с ним.
public class ReportAppService(
    IReportService reportService,
    IReviewService reviewService,
    IReviewCommentService commentService,
    IUserService userService) : IReportAppService
{
    // Как у Reports в базе.
    private const int MaxTextLength = 1000;
    private const int MaxPageSize = 100;

    public async Task ReportAsync(Guid userId, NewReportViewModel report)
    {
        var target = InputValidation.ParseName<ReportTarget>(report.Target, "report target");
        var reason = InputValidation.ParseName<ReportReason>(report.Reason, "report reason");
        var text = InputValidation.OptionalText(report.Text, MaxTextLength, "Report text");
        if (reason == ReportReason.Other && text is null)
            throw new ValidationException("Describe the violation.");

        await reportService.CreateAsync(userId, target, report.TargetId, reason, text);
    }

    public async Task<PagedViewModel<ReportedItemViewModel>> GetModerationQueueAsync(int page = 1, int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var items = await reportService.GetQueueAsync((page - 1) * pageSize, pageSize);
        var totalCount = await reportService.CountQueueAsync();

        return new()
        {
            Items = items.Select(ToViewModel).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task ModerateAsync(Guid reportId, Guid moderatorId, bool approve)
    {
        if (!approve)
        {
            await reportService.DismissAsync(reportId);
            return;
        }

        var (target, targetId) = await reportService.GetPendingTargetAsync(reportId);
        switch (target)
        {
            case ReportTarget.Review:
                await reviewService.SetStatusAsync(targetId, ReviewStatus.Rejected);
                break;
            case ReportTarget.Comment:
                await commentService.RemoveAsync(targetId, moderatorId, isStaff: true);
                break;
            case ReportTarget.Avatar:
                await userService.RemoveAvatarAsync(targetId);
                break;
        }
    }

    private static ReportedItemViewModel ToViewModel(ReportedItem item) =>
        new()
        {
            Id = item.Id,
            Target = item.Target.ToString(),
            TargetId = item.TargetId,
            AuthorId = item.AuthorId,
            AuthorName = item.AuthorName,
            AuthorReviewerId = item.AuthorReviewerId,
            AuthorAvatarUpdatedAt = item.AuthorAvatarUpdatedAt,
            ReviewerId = item.ReviewerId,
            ReviewerName = item.ReviewerName,
            Text = item.Text,
            Reports = item.Reports.Select(ToViewModel).ToList()
        };

    private static ReportViewModel ToViewModel(ReportDetails report) =>
        new()
        {
            Id = report.Id,
            Reason = report.Reason.ToString(),
            Text = report.Text,
            ReporterName = report.ReporterName,
            CreatedAt = report.CreatedAt
        };
}
