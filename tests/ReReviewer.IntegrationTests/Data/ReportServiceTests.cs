using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Models;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Data;

[Collection(DatabaseCollection.Name)]
public class ReportServiceTests(DatabaseFixture database)
{
    // Автор отзыва, автор комментария под ним (у него есть аватарка) и двое, кто жалуется.
    private sealed record Setup(Guid ReviewId, Guid ReviewAuthor, Guid CommentId, Guid CommentAuthor, Guid First, Guid Second);

    #region Подача

    [Theory]
    [InlineData(ReportTarget.Review)]
    [InlineData(ReportTarget.Comment)]
    [InlineData(ReportTarget.Avatar)]
    public async Task CreateAsync_SavesPendingReport_OnlyOncePerUser(ReportTarget target)
    {
        var s = await ArrangeAsync();

        await ReportAsync(s.First, target, IdOf(s, target), ReportReason.Abuse, "Грубо");

        var item = await QueuedAsync(IdOf(s, target));
        var report = item.Reports.ShouldHaveSingleItem();
        (item.Target, report.Reason, report.Text, report.ReporterName).ShouldBe((target, ReportReason.Abuse, "Грубо", "user"));
        report.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
        item.Id.ShouldBe(report.Id);
        (await Should.ThrowAsync<ValidationException>(() => ReportAsync(s.First, target, IdOf(s, target))))
            .Message.ShouldBe("You have already reported this.");
    }

    [Theory]
    [InlineData(ReportTarget.Review)]
    [InlineData(ReportTarget.Comment)]
    [InlineData(ReportTarget.Avatar)]
    public async Task CreateAsync_OwnContent_ThrowsValidation(ReportTarget target)
    {
        var s = await ArrangeAsync();
        var owner = target == ReportTarget.Review ? s.ReviewAuthor : s.CommentAuthor;

        (await Should.ThrowAsync<ValidationException>(() => ReportAsync(owner, target, IdOf(s, target))))
            .Message.ShouldBe("You cannot report your own content.");
    }

    [Theory]
    [InlineData(ReportTarget.Review, "Review not found.")]
    [InlineData(ReportTarget.Comment, "Comment not found.")]
    [InlineData(ReportTarget.Avatar, "Avatar not found.")]
    public async Task CreateAsync_UnknownTarget_ThrowsKeyNotFound(ReportTarget target, string message)
    {
        var s = await ArrangeAsync();

        (await Should.ThrowAsync<KeyNotFoundException>(() => ReportAsync(s.First, target, Guid.NewGuid()))).Message.ShouldBe(message);
    }

    // Жалуются только на то, что видно на сайте.
    [Fact]
    public async Task CreateAsync_HiddenTargets_ThrowKeyNotFound()
    {
        var s = await ArrangeAsync();
        await using var db = database.CreateContext();
        await new ReviewCommentService(db).CreateAsync(s.First, s.ReviewId, s.CommentId, "reply");
        await new ReviewCommentService(db).RemoveAsync(s.CommentId, s.CommentAuthor, isStaff: false);
        await Should.ThrowAsync<KeyNotFoundException>(() => ReportAsync(s.First, ReportTarget.Comment, s.CommentId));

        await db.Reviews.Where(r => r.Id == s.ReviewId).ExecuteUpdateAsync(r => r.SetProperty(x => x.Status, ReviewStatus.Pending));
        await Should.ThrowAsync<KeyNotFoundException>(() => ReportAsync(s.First, ReportTarget.Review, s.ReviewId));

        // У автора отзыва аватарки нет.
        await Should.ThrowAsync<KeyNotFoundException>(() => ReportAsync(s.First, ReportTarget.Avatar, s.ReviewAuthor));
    }

    #endregion

    #region Очередь

    [Fact]
    public async Task GetQueueAsync_GroupsByTarget_AndDescribesIt()
    {
        var s = await ArrangeAsync();
        await ReportAsync(s.First, ReportTarget.Review, s.ReviewId, ReportReason.Spam);
        await ReportAsync(s.Second, ReportTarget.Review, s.ReviewId, ReportReason.Other, "Подробности");
        await ReportAsync(s.First, ReportTarget.Comment, s.CommentId);
        await ReportAsync(s.First, ReportTarget.Avatar, s.CommentAuthor);

        await using var db = database.CreateContext();
        var review = await db.Reviews.SingleAsync(r => r.Id == s.ReviewId);

        var reported = await QueuedAsync(s.ReviewId);
        reported.Reports.Select(r => (r.Reason, r.Text)).ShouldBe([(ReportReason.Spam, null), (ReportReason.Other, "Подробности")]);
        (reported.AuthorId, reported.AuthorName, reported.ReviewerId, reported.ReviewerName, reported.Text)
            .ShouldBe((s.ReviewAuthor, "user", review.ReviewerId, review.Reviewer.FullName, "Text"));

        var comment = await QueuedAsync(s.CommentId);
        (comment.AuthorId, comment.ReviewerId, comment.Text).ShouldBe((s.CommentAuthor, review.ReviewerId, "comment"));

        var avatar = await QueuedAsync(s.CommentAuthor);
        (avatar.AuthorId, avatar.AuthorName, avatar.ReviewerId, avatar.ReviewerName, avatar.Text)
            .ShouldBe((s.CommentAuthor, "user", null, null, null));
        avatar.AuthorAvatarUpdatedAt.ShouldNotBeNull().Kind.ShouldBe(DateTimeKind.Utc);
    }

    // Аккаунт и подтверждённый профиль — одно лицо: автор виден под именем профиля.
    [Fact]
    public async Task GetQueueAsync_LinkedAuthor_IsShownAsReviewerProfile()
    {
        var s = await ArrangeAsync();
        await using var db = database.CreateContext();
        var profile = await TestData.ReviewerAsync(db, s.CommentAuthor);
        await ReportAsync(s.First, ReportTarget.Comment, s.CommentId);

        var item = await QueuedAsync(s.CommentId);

        (item.AuthorName, item.AuthorReviewerId).ShouldBe((profile.FullName, profile.Id));
    }

    [Fact]
    public async Task GetQueueAsync_MoreReportsFirst_CountsTargets_AndPages()
    {
        await using (var clean = database.CreateContext())
            await clean.Reports.ExecuteDeleteAsync();
        var s = await ArrangeAsync();
        await ReportAsync(s.First, ReportTarget.Comment, s.CommentId);
        await ReportAsync(s.First, ReportTarget.Avatar, s.CommentAuthor);
        await ReportAsync(s.First, ReportTarget.Review, s.ReviewId);
        await ReportAsync(s.Second, ReportTarget.Review, s.ReviewId);

        await using var db = database.CreateContext();
        var service = new ReportService(db);

        (await service.CountQueueAsync()).ShouldBe(3);
        (await service.GetQueueAsync()).Select(i => i.TargetId).ShouldBe([s.ReviewId, s.CommentId, s.CommentAuthor]);
        (await service.GetQueueAsync(skip: 1, take: 1)).Single().TargetId.ShouldBe(s.CommentId);
        (await service.GetQueueAsync(skip: 5, take: 5)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DismissAsync_ClosesAllReportsOnTarget_AndSameUsersCannotRepeat()
    {
        var s = await ArrangeAsync();
        await ReportAsync(s.First, ReportTarget.Comment, s.CommentId);
        await ReportAsync(s.Second, ReportTarget.Comment, s.CommentId);
        var item = await QueuedAsync(s.CommentId);

        await using (var db = database.CreateContext())
            await new ReportService(db).DismissAsync(item.Id);

        (await FindAsync(s.CommentId)).ShouldBeNull();
        await using var check = database.CreateContext();
        (await Should.ThrowAsync<KeyNotFoundException>(() => new ReportService(check).DismissAsync(item.Id))).Message.ShouldBe("Report not found.");
        await Should.ThrowAsync<ValidationException>(() => ReportAsync(s.First, ReportTarget.Comment, s.CommentId));

        // Новый человек пожаловаться может, и в очереди видна только его жалоба.
        await ReportAsync(s.ReviewAuthor, ReportTarget.Comment, s.CommentId);
        (await QueuedAsync(s.CommentId)).Reports.ShouldHaveSingleItem();
    }

    #endregion

    #region Жалоба уходит вместе с тем, на что жаловались

    [Fact]
    public async Task RejectingOrDeletingReview_RemovesItsReports()
    {
        var rejected = await ArrangeAsync();
        var deleted = await ArrangeAsync();
        await ReportAsync(rejected.First, ReportTarget.Review, rejected.ReviewId);
        await ReportAsync(deleted.First, ReportTarget.Review, deleted.ReviewId);
        await ReportAsync(deleted.First, ReportTarget.Comment, deleted.CommentId);

        await using (var db = database.CreateContext())
        {
            await new ReviewService(db).SetStatusAsync(rejected.ReviewId, ReviewStatus.Rejected);
            await new ReviewService(db).DeleteOwnAsync(deleted.ReviewId, deleted.ReviewAuthor);
        }

        (await FindAsync(rejected.ReviewId)).ShouldBeNull();
        (await FindAsync(deleted.ReviewId)).ShouldBeNull();
        (await FindAsync(deleted.CommentId)).ShouldBeNull();
    }

    // Отзыв исправили, он заново прошёл модерацию: прежние жалобы были на другой текст, и пожаловаться можно снова.
    [Fact]
    public async Task EditingReview_RemovesItsReports_AndAllowsNewOnes()
    {
        var s = await ArrangeAsync();
        await ReportAsync(s.First, ReportTarget.Review, s.ReviewId);

        await using (var db = database.CreateContext())
            await new ReviewService(db).EditAsync(s.ReviewId, s.ReviewAuthor, new ReviewInput("Changed", 5, [], await TestData.AllCriteriaAsync(db)));
        (await FindAsync(s.ReviewId)).ShouldBeNull();

        await using (var db = database.CreateContext())
            await new ReviewService(db).SetStatusAsync(s.ReviewId, ReviewStatus.Published);
        await ReportAsync(s.First, ReportTarget.Review, s.ReviewId);
        (await QueuedAsync(s.ReviewId)).Text.ShouldBe("Changed");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletingComment_RemovesItsReports(bool hasReplies)
    {
        var s = await ArrangeAsync();
        await ReportAsync(s.First, ReportTarget.Comment, s.CommentId);

        await using (var db = database.CreateContext())
        {
            var comments = new ReviewCommentService(db);
            if (hasReplies)
                await comments.CreateAsync(s.Second, s.ReviewId, s.CommentId, "reply");
            await comments.RemoveAsync(s.CommentId, s.CommentAuthor, isStaff: false);
        }

        (await FindAsync(s.CommentId)).ShouldBeNull();
        await using var check = database.CreateContext();
        (await check.Reports.AnyAsync(r => r.CommentId == s.CommentId)).ShouldBeFalse();
        (await check.ReviewComments.AnyAsync(c => c.Id == s.CommentId)).ShouldBe(hasReplies);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReplacingOrRemovingAvatar_RemovesItsReports(bool replace)
    {
        var s = await ArrangeAsync();
        await ReportAsync(s.First, ReportTarget.Avatar, s.CommentAuthor);
        var old = await QueuedAsync(s.CommentAuthor);

        await using (var db = database.CreateContext())
        {
            if (replace)
                await new UserService(db).SetAvatarAsync(s.CommentAuthor, [4, 5, 6], "image/png");
            else
                await new UserService(db).RemoveAvatarAsync(s.CommentAuthor);
        }

        (await FindAsync(s.CommentAuthor)).ShouldBeNull();
        await using var check = database.CreateContext();
        await Should.ThrowAsync<KeyNotFoundException>(() => new ReportService(check).GetPendingTargetAsync(old.Id));
        if (replace)
        {
            // На новую картинку жалуются заново, а решение по старой жалобе её не тронет.
            await ReportAsync(s.First, ReportTarget.Avatar, s.CommentAuthor);
            (await QueuedAsync(s.CommentAuthor)).Id.ShouldNotBe(old.Id);
        }
    }

    #endregion

    #region Удаление аккаунта

    // Каскада от пользователя нет: жалобы убирает UserService, иначе аккаунт было бы не удалить.
    [Fact]
    public async Task DeletingReporter_RemovesTheirReports()
    {
        var s = await ArrangeAsync();
        foreach (var target in Enum.GetValues<ReportTarget>())
            await ReportAsync(s.First, target, IdOf(s, target));
        await ReportAsync(s.Second, ReportTarget.Review, s.ReviewId);

        await DeleteUserAsync(s.First);

        (await QueuedAsync(s.ReviewId)).Reports.ShouldHaveSingleItem();
        (await FindAsync(s.CommentId)).ShouldBeNull();
        (await FindAsync(s.CommentAuthor)).ShouldBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletingReportedUser_RemovesReportsOnTheirContent(bool hasReplies)
    {
        var s = await ArrangeAsync();
        await ReportAsync(s.First, ReportTarget.Comment, s.CommentId);
        await ReportAsync(s.First, ReportTarget.Avatar, s.CommentAuthor);
        await ReportAsync(s.First, ReportTarget.Review, s.ReviewId);
        if (hasReplies)
        {
            await using var db = database.CreateContext();
            await new ReviewCommentService(db).CreateAsync(s.Second, s.ReviewId, s.CommentId, "reply");
        }

        await DeleteUserAsync(s.CommentAuthor);
        (await FindAsync(s.CommentId)).ShouldBeNull();
        (await FindAsync(s.CommentAuthor)).ShouldBeNull();

        await DeleteUserAsync(s.ReviewAuthor);
        (await FindAsync(s.ReviewId)).ShouldBeNull();
    }

    #endregion

    // В базе нельзя сохранить жалобу ни на что или сразу на два.
    [Fact]
    public async Task Database_RejectsReportWithoutExactlyOneTarget()
    {
        var s = await ArrangeAsync();

        foreach (var report in new[]
                 {
                     new Report { ReporterId = s.First, Reason = ReportReason.Spam },
                     new Report { ReporterId = s.First, Reason = ReportReason.Spam, ReviewId = s.ReviewId, CommentId = s.CommentId }
                 })
        {
            await using var db = database.CreateContext();
            db.Reports.Add(report);
            await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    private async Task<Setup> ArrangeAsync()
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);
        var author = await TestData.UserAsync(db);
        await new UserService(db).SetAvatarAsync(author.Id, [1, 2, 3], "image/png");
        var comment = await new ReviewCommentService(db).CreateAsync(author.Id, review.Id, null, "comment");

        return new Setup(review.Id, review.UserId, comment.Id, author.Id, (await TestData.UserAsync(db)).Id, (await TestData.UserAsync(db)).Id);
    }

    private static Guid IdOf(Setup s, ReportTarget target) =>
        target switch
        {
            ReportTarget.Review => s.ReviewId,
            ReportTarget.Comment => s.CommentId,
            _ => s.CommentAuthor
        };

    private async Task ReportAsync(Guid reporterId, ReportTarget target, Guid targetId, ReportReason reason = ReportReason.Spam, string? text = null)
    {
        await using var db = database.CreateContext();
        await new ReportService(db).CreateAsync(reporterId, target, targetId, reason, text);
    }

    private async Task<ReportedItem?> FindAsync(Guid targetId)
    {
        await using var db = database.CreateContext();

        return (await new ReportService(db).GetQueueAsync(take: 100)).SingleOrDefault(i => i.TargetId == targetId);
    }

    private async Task<ReportedItem> QueuedAsync(Guid targetId) =>
        (await FindAsync(targetId)).ShouldNotBeNull();

    private async Task DeleteUserAsync(Guid userId)
    {
        await using var db = database.CreateContext();
        (await new UserService(db).DeleteAsync(userId)).ShouldBeTrue();
    }
}
