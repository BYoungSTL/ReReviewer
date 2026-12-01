using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Services;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.UnitTests.Services;

public class ReportAppServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid TargetId = Guid.NewGuid();
    private static readonly Guid ReportId = Guid.NewGuid();

    private readonly IReportService _reports = Substitute.For<IReportService>();
    private readonly IReviewService _reviews = Substitute.For<IReviewService>();
    private readonly IReviewCommentService _comments = Substitute.For<IReviewCommentService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ReportAppService _service;

    public ReportAppServiceTests() =>
        _service = new ReportAppService(_reports, _reviews, _comments, _users);

    #region Подача

    [Theory]
    [InlineData("review", "spam", "  ", ReportTarget.Review, ReportReason.Spam, null)]
    [InlineData("Comment", "Abuse", " Грубо ", ReportTarget.Comment, ReportReason.Abuse, "Грубо")]
    [InlineData("AVATAR", "other", "Чужое фото", ReportTarget.Avatar, ReportReason.Other, "Чужое фото")]
    public async Task ReportAsync_ParsesInput(
        string target, string reason, string text, ReportTarget expectedTarget, ReportReason expectedReason, string? expectedText)
    {
        await _service.ReportAsync(UserId, new() { Target = target, TargetId = TargetId, Reason = reason, Text = text });

        await _reports.Received(1).CreateAsync(UserId, expectedTarget, TargetId, expectedReason, expectedText, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("User", "Spam", null, "Unknown report target 'User'. Allowed: Review, Comment, Avatar.")]
    [InlineData("0", "Spam", null, "Unknown report target '0'. Allowed: Review, Comment, Avatar.")]
    [InlineData("Review", "", null, "Unknown report reason ''. Allowed: Spam, Abuse, Inappropriate, Other.")]
    [InlineData("Review", "Other", "  ", "Describe the violation.")]
    public async Task ReportAsync_InvalidInput_ThrowsBeforeCallingService(string target, string reason, string? text, string message)
    {
        var exception = await Should.ThrowAsync<ValidationException>(
            () => _service.ReportAsync(UserId, new() { Target = target, TargetId = TargetId, Reason = reason, Text = text }));

        exception.Message.ShouldBe(message);
        await _reports.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task ReportAsync_TooLongText_Throws()
    {
        var report = new NewReportViewModel { Target = "Review", TargetId = TargetId, Reason = "Spam", Text = new string('x', 1001) };

        (await Should.ThrowAsync<ValidationException>(() => _service.ReportAsync(UserId, report)))
            .Message.ShouldBe("Report text must be at most 1000 characters long.");
    }

    #endregion

    #region Решение

    [Fact]
    public async Task ModerateAsync_ApproveReview_UnpublishesIt()
    {
        Pending(ReportTarget.Review);

        await _service.ModerateAsync(ReportId, UserId, approve: true);

        await _reviews.Received(1).SetStatusAsync(TargetId, ReviewStatus.Rejected, Arg.Any<CancellationToken>());
        await _comments.DidNotReceiveWithAnyArgs().RemoveAsync(default, default, default);
        await _users.DidNotReceiveWithAnyArgs().RemoveAvatarAsync(default);
    }

    [Fact]
    public async Task ModerateAsync_ApproveComment_DeletesItAsStaff()
    {
        Pending(ReportTarget.Comment);

        await _service.ModerateAsync(ReportId, UserId, approve: true);

        await _comments.Received(1).RemoveAsync(TargetId, UserId, true, Arg.Any<CancellationToken>());
        await _reviews.DidNotReceiveWithAnyArgs().SetStatusAsync(default, default);
    }

    [Fact]
    public async Task ModerateAsync_ApproveAvatar_RemovesIt()
    {
        Pending(ReportTarget.Avatar);

        await _service.ModerateAsync(ReportId, UserId, approve: true);

        await _users.Received(1).RemoveAvatarAsync(TargetId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ModerateAsync_Reject_OnlyDismisses()
    {
        await _service.ModerateAsync(ReportId, UserId, approve: false);

        await _reports.Received(1).DismissAsync(ReportId, Arg.Any<CancellationToken>());
        await _reviews.DidNotReceiveWithAnyArgs().SetStatusAsync(default, default);
        await _comments.DidNotReceiveWithAnyArgs().RemoveAsync(default, default, default);
        await _users.DidNotReceiveWithAnyArgs().RemoveAvatarAsync(default);
    }

    [Fact]
    public async Task ModerateAsync_AlreadyDecided_ChangesNothing()
    {
        _reports.GetPendingTargetAsync(ReportId, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(ReportTarget, Guid)>(new KeyNotFoundException("Report not found.")));

        await Should.ThrowAsync<KeyNotFoundException>(() => _service.ModerateAsync(ReportId, UserId, approve: true));

        await _reviews.DidNotReceiveWithAnyArgs().SetStatusAsync(default, default);
    }

    #endregion

    [Theory]
    [InlineData(0, 1000, 0, 100, 1, 100)]
    [InlineData(2, 10, 10, 10, 2, 10)]
    public async Task GetModerationQueueAsync_NormalizesPaging_AndMaps(int page, int pageSize, int skip, int take, int expectedPage, int expectedSize)
    {
        var report = new ReportDetails(ReportId, ReportReason.Abuse, "Грубо", "reader", DateTime.UtcNow);
        _reports.GetQueueAsync(skip, take, Arg.Any<CancellationToken>()).Returns((IReadOnlyList<ReportedItem>)
            [new(ReportId, ReportTarget.Comment, TargetId, UserId, "author", null, null, null, "Reviewer", "Текст", [report])]);
        _reports.CountQueueAsync(Arg.Any<CancellationToken>()).Returns(7);

        var result = await _service.GetModerationQueueAsync(page, pageSize);

        (result.Page, result.PageSize, result.TotalCount).ShouldBe((expectedPage, expectedSize, 7));
        var item = result.Items.ShouldHaveSingleItem();
        (item.Id, item.Target, item.TargetId, item.AuthorId, item.ReviewerName, item.Text)
            .ShouldBe((ReportId, "Comment", TargetId, UserId, "Reviewer", "Текст"));
        var mapped = item.Reports.ShouldHaveSingleItem();
        (mapped.Reason, mapped.Text, mapped.ReporterName).ShouldBe(("Abuse", "Грубо", "reader"));
    }

    private void Pending(ReportTarget target) =>
        _reports.GetPendingTargetAsync(ReportId, Arg.Any<CancellationToken>()).Returns((target, TargetId));
}
