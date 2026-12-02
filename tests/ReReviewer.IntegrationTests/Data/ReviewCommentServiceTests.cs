using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Models;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Data;

[Collection(DatabaseCollection.Name)]
public class ReviewCommentServiceTests(DatabaseFixture database)
{
    private sealed record Setup(Guid ReviewId, Guid First, Guid Second);

    #region Создание и чтение

    [Fact]
    public async Task CreateAsync_ReturnsCommentWithAuthor()
    {
        var s = await ArrangeAsync();

        var comment = await CommentAsync(s.ReviewId, s.First, "Согласен");

        (comment.ReviewId, comment.ParentId, comment.UserId, comment.UserName, comment.UserReviewerId, comment.Text, comment.IsDeleted)
            .ShouldBe((s.ReviewId, (Guid?)null, (Guid?)s.First, "user", (Guid?)null, "Согласен", false));
        comment.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
        comment.CreatedAt.ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(-5));
    }

    // Аккаунт и подтверждённый профиль обзорщика — одно лицо: комментарий подписан именем профиля.
    [Fact]
    public async Task CreateAsync_LinkedAccount_IsShownAsReviewerProfile()
    {
        var s = await ArrangeAsync();
        await using var db = database.CreateContext();
        var profile = await TestData.ReviewerAsync(db, s.First);

        var comment = await CommentAsync(s.ReviewId, s.First, "Отвечу как автор");

        (comment.UserName, comment.UserReviewerId).ShouldBe((profile.FullName, (Guid?)profile.Id));
    }

    [Fact]
    public async Task GetThreadsAsync_NewestFirst_WithRepliesInOrder_AndPaging()
    {
        var s = await ArrangeAsync();
        var old = await CommentAsync(s.ReviewId, s.First, "old");
        var recent = await CommentAsync(s.ReviewId, s.Second, "recent");
        await CommentAsync(s.ReviewId, s.Second, "reply 1", old.Id);
        await CommentAsync(s.ReviewId, s.First, "reply 2", old.Id);

        await using var db = database.CreateContext();
        var service = new ReviewCommentService(db);
        var threads = await service.GetThreadsAsync(s.ReviewId, null);

        threads.Select(t => t.Comment.Text).ShouldBe(["recent", "old"]);
        threads[0].Replies.ShouldBeEmpty();
        threads[1].Replies.Select(r => r.Text).ShouldBe(["reply 1", "reply 2"]);
        (await service.GetThreadsAsync(s.ReviewId, null, skip: 1, take: 1)).Single().Comment.Id.ShouldBe(old.Id);
        (await service.CountThreadsAsync(s.ReviewId)).ShouldBe(2);
        (await new ReviewVoteService(db).GetReactionsAsync([s.ReviewId], null)).Single().CommentCount.ShouldBe(4);
        recent.Id.ShouldBe(threads[0].Comment.Id);
    }

    // Лайки считаются без дизлайков, среди равных — новые сверху. Ответы в любом порядке — от старых к новым.
    [Fact]
    public async Task GetThreadsAsync_SortsTopLevel_ByDateOrLikes()
    {
        var s = await ArrangeAsync();
        Guid third, fourth;
        await using (var db = database.CreateContext())
            (third, fourth) = ((await TestData.UserAsync(db)).Id, (await TestData.UserAsync(db)).Id);
        var old = await CommentAsync(s.ReviewId, s.First, "old");
        var liked = await CommentAsync(s.ReviewId, s.First, "liked");
        await CommentAsync(s.ReviewId, s.First, "quiet");
        var disliked = await CommentAsync(s.ReviewId, s.First, "disliked");
        await CommentAsync(s.ReviewId, s.Second, "reply 1", old.Id);
        await CommentAsync(s.ReviewId, s.First, "reply 2", old.Id);
        await VoteAsync(s.Second, old.Id, VoteType.Like);
        await VoteAsync(s.Second, liked.Id, VoteType.Like);
        await VoteAsync(third, liked.Id, VoteType.Like);
        await VoteAsync(fourth, liked.Id, VoteType.Dislike);
        await VoteAsync(third, disliked.Id, VoteType.Dislike);

        string[] Texts(IReadOnlyList<CommentThread> threads) =>
            threads.Select(t => t.Comment.Text).ToArray();

        Texts(await ThreadsAsync(s.ReviewId)).ShouldBe(["disliked", "quiet", "liked", "old"]);
        Texts(await ThreadsAsync(s.ReviewId, sort: ContentSort.Oldest)).ShouldBe(["old", "liked", "quiet", "disliked"]);
        var byLikes = await ThreadsAsync(s.ReviewId, sort: ContentSort.Likes);
        Texts(byLikes).ShouldBe(["liked", "old", "disliked", "quiet"]);
        byLikes[1].Replies.Select(r => r.Text).ShouldBe(["reply 1", "reply 2"]);
        byLikes[1].Comment.LikeCount.ShouldBe(1);

        await using var check = database.CreateContext();
        var page = await new ReviewCommentService(check).GetThreadsAsync(s.ReviewId, null, skip: 1, take: 2, ContentSort.Likes);
        Texts(page).ShouldBe(["old", "disliked"]);
    }

    [Fact]
    public async Task CreateAsync_ReplyToReply_ThrowsValidation()
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.First, "top");
        var reply = await CommentAsync(s.ReviewId, s.Second, "reply", comment.Id);

        (await Should.ThrowAsync<ValidationException>(() => CommentAsync(s.ReviewId, s.First, "deeper", reply.Id)))
            .Message.ShouldBe("Replies can only be added to a top-level comment.");
    }

    [Fact]
    public async Task CreateAsync_ReplyToCommentOfAnotherReview_ThrowsKeyNotFound()
    {
        var s = await ArrangeAsync();
        var other = await ArrangeAsync();
        var foreign = await CommentAsync(other.ReviewId, other.First, "elsewhere");

        (await Should.ThrowAsync<KeyNotFoundException>(() => CommentAsync(s.ReviewId, s.First, "reply", foreign.Id)))
            .Message.ShouldBe("Comment not found.");
    }

    [Theory]
    [InlineData(ReviewStatus.Pending)]
    [InlineData(ReviewStatus.Rejected)]
    public async Task UnpublishedReview_HidesDiscussion(ReviewStatus status)
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.First, "before");
        await using var db = database.CreateContext();
        await db.Reviews.Where(r => r.Id == s.ReviewId).ExecuteUpdateAsync(r => r.SetProperty(x => x.Status, status));
        var service = new ReviewCommentService(db);

        await Should.ThrowAsync<KeyNotFoundException>(() => service.GetThreadsAsync(s.ReviewId, s.First));
        await Should.ThrowAsync<KeyNotFoundException>(() => service.CreateAsync(s.First, s.ReviewId, null, "after"));
        await Should.ThrowAsync<KeyNotFoundException>(() => service.SetVoteAsync(s.Second, comment.Id, VoteType.Like));

        await db.Reviews.Where(r => r.Id == s.ReviewId).ExecuteUpdateAsync(r => r.SetProperty(x => x.Status, ReviewStatus.Published));
        (await service.GetThreadsAsync(s.ReviewId, s.First)).Single().Comment.Text.ShouldBe("before");
    }

    #endregion

    #region Удаление

    [Fact]
    public async Task RemoveAsync_CommentWithoutReplies_DeletesItWithVotes()
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.First, "top");
        await VoteAsync(s.Second, comment.Id, VoteType.Like);

        await RemoveAsync(comment.Id, s.First);

        await using var check = database.CreateContext();
        (await check.ReviewComments.AnyAsync(c => c.Id == comment.Id)).ShouldBeFalse();
        (await check.ReviewCommentVotes.AnyAsync(v => v.CommentId == comment.Id)).ShouldBeFalse();
    }

    // Чужие ответы не пропадают: комментарий остаётся местом без автора, текста и голосов.
    [Fact]
    public async Task RemoveAsync_CommentWithReplies_KeepsPlaceholder_UntilLastReplyIsRemoved()
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.First, "top");
        var reply1 = await CommentAsync(s.ReviewId, s.Second, "reply 1", comment.Id);
        var reply2 = await CommentAsync(s.ReviewId, s.Second, "reply 2", comment.Id);
        await VoteAsync(s.Second, comment.Id, VoteType.Like);

        await RemoveAsync(comment.Id, s.First);

        var thread = (await ThreadsAsync(s.ReviewId)).Single();
        (thread.Comment.IsDeleted, thread.Comment.Text, thread.Comment.UserId, thread.Comment.UserName, thread.Comment.LikeCount)
            .ShouldBe((true, string.Empty, (Guid?)null, (string?)null, 0));
        thread.Replies.Select(r => r.Text).ShouldBe(["reply 1", "reply 2"]);
        (await Should.ThrowAsync<ValidationException>(() => CommentAsync(s.ReviewId, s.First, "late", comment.Id)))
            .Message.ShouldBe("This comment has been deleted.");
        await Should.ThrowAsync<KeyNotFoundException>(() => RemoveAsync(comment.Id, s.First));
        await Should.ThrowAsync<KeyNotFoundException>(() => VoteAsync(s.Second, comment.Id, VoteType.Like));

        await RemoveAsync(reply1.Id, s.Second);
        (await ThreadsAsync(s.ReviewId)).Single().Replies.Single().Id.ShouldBe(reply2.Id);

        await RemoveAsync(reply2.Id, s.Second);
        (await ThreadsAsync(s.ReviewId)).ShouldBeEmpty();
        await using var check = database.CreateContext();
        (await check.ReviewComments.AnyAsync(c => c.ReviewId == s.ReviewId)).ShouldBeFalse();
    }

    [Fact]
    public async Task RemoveAsync_ForeignComment_OnlyStaffCan()
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.First, "top");

        (await Should.ThrowAsync<UnauthorizedAccessException>(() => RemoveAsync(comment.Id, s.Second)))
            .Message.ShouldBe("Only the author or a moderator can delete this comment.");
        await RemoveAsync(comment.Id, s.Second, isStaff: true);

        (await ThreadsAsync(s.ReviewId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeletingReview_RemovesDiscussionWithReplies()
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);
        var user = await TestData.UserAsync(db);
        var comment = await CommentAsync(review.Id, user.Id, "top");
        await CommentAsync(review.Id, user.Id, "reply", comment.Id);
        await VoteAsync(review.UserId, comment.Id, VoteType.Like);

        await using (var other = database.CreateContext())
            await new ReviewService(other).DeleteOwnAsync(review.Id, review.UserId);

        await using var check = database.CreateContext();
        (await check.ReviewComments.AnyAsync(c => c.ReviewId == review.Id)).ShouldBeFalse();
        (await check.ReviewCommentVotes.AnyAsync(v => v.CommentId == comment.Id)).ShouldBeFalse();
    }

    #endregion

    #region Голоса

    [Fact]
    public async Task SetVoteAsync_SetsChangesAndClears()
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.First, "top");

        (await VoteAsync(s.Second, comment.Id, VoteType.Like)).ShouldBe(new CommentVotes(comment.Id, 1, 0, VoteType.Like));
        (await VoteAsync(s.Second, comment.Id, VoteType.Dislike)).ShouldBe(new CommentVotes(comment.Id, 0, 1, VoteType.Dislike));
        (await ThreadsAsync(s.ReviewId, s.Second)).Single().Comment.MyVote.ShouldBe(VoteType.Dislike);
        (await ThreadsAsync(s.ReviewId, s.First)).Single().Comment.MyVote.ShouldBeNull();
        (await VoteAsync(s.Second, comment.Id, null)).ShouldBe(new CommentVotes(comment.Id, 0, 0, null));
    }

    [Fact]
    public async Task SetVoteAsync_OwnComment_ThrowsValidation()
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.First, "top");

        (await Should.ThrowAsync<ValidationException>(() => VoteAsync(s.First, comment.Id, VoteType.Like)))
            .Message.ShouldBe("You cannot vote for your own comment.");
    }

    #endregion

    #region Удаление аккаунта

    // Каскада от пользователя в базе нет: голоса и комментарии убирает UserService, не трогая чужие ответы.
    [Fact]
    public async Task DeletingUser_RemovesVotesAndComments_ButKeepsRepliesOfOthers()
    {
        var s = await ArrangeAsync();
        var answered = await CommentAsync(s.ReviewId, s.First, "answered");
        var foreignReply = await CommentAsync(s.ReviewId, s.Second, "foreign reply", answered.Id);
        await CommentAsync(s.ReviewId, s.First, "own reply", answered.Id);
        await CommentAsync(s.ReviewId, s.First, "lonely");
        var foreign = await CommentAsync(s.ReviewId, s.Second, "foreign");
        await CommentAsync(s.ReviewId, s.First, "reply to foreign", foreign.Id);
        await VoteAsync(s.First, foreign.Id, VoteType.Like);
        await VoteAsync(s.Second, answered.Id, VoteType.Like);
        await using (var db = database.CreateContext())
            await new ReviewVoteService(db).SetVoteAsync(s.First, s.ReviewId, VoteType.Dislike);

        await DeleteUserAsync(s.First);

        var threads = await ThreadsAsync(s.ReviewId);
        threads.Select(t => (t.Comment.Id, t.Comment.IsDeleted)).ShouldBe([(foreign.Id, false), (answered.Id, true)]);
        threads[0].Replies.ShouldBeEmpty();
        threads[0].Comment.LikeCount.ShouldBe(0);
        threads[1].Replies.Single().Id.ShouldBe(foreignReply.Id);
        (threads[1].Comment.Text, threads[1].Comment.UserId, threads[1].Comment.LikeCount).ShouldBe((string.Empty, (Guid?)null, 0));
        await using var check = database.CreateContext();
        (await check.ReviewVotes.AnyAsync(v => v.UserId == s.First)).ShouldBeFalse();
        (await check.Users.AnyAsync(u => u.Id == s.First)).ShouldBeFalse();
    }

    // Комментарий уже удалён и держался только на ответе этого пользователя: вместе с ответом пропадает и его место.
    [Fact]
    public async Task DeletingUser_RemovesPlaceholdersLeftWithoutReplies()
    {
        var s = await ArrangeAsync();
        var comment = await CommentAsync(s.ReviewId, s.Second, "top");
        await CommentAsync(s.ReviewId, s.First, "reply", comment.Id);
        await RemoveAsync(comment.Id, s.Second);

        await DeleteUserAsync(s.First);

        (await ThreadsAsync(s.ReviewId)).ShouldBeEmpty();
    }

    // Автор отзыва: вместе с аккаунтом каскадом уходит отзыв и всё чужое обсуждение под ним.
    [Fact]
    public async Task DeletingReviewAuthor_RemovesDiscussionOfOthers()
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);
        var other = await TestData.UserAsync(db);
        var comment = await CommentAsync(review.Id, other.Id, "top");
        await CommentAsync(review.Id, review.UserId, "reply of the author", comment.Id);
        await CommentAsync(review.Id, other.Id, "reply", comment.Id);
        await VoteAsync(review.UserId, comment.Id, VoteType.Like);
        await new ReviewVoteService(db).SetVoteAsync(other.Id, review.Id, VoteType.Like);

        await DeleteUserAsync(review.UserId);

        await using var check = database.CreateContext();
        (await check.Reviews.AnyAsync(r => r.Id == review.Id)).ShouldBeFalse();
        (await check.ReviewComments.AnyAsync(c => c.ReviewId == review.Id)).ShouldBeFalse();
        (await check.ReviewVotes.AnyAsync(v => v.ReviewId == review.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeletingUnknownUser_ReturnsFalse()
    {
        await using var db = database.CreateContext();

        (await new UserService(db).DeleteAsync(Guid.NewGuid())).ShouldBeFalse();
    }

    #endregion

    private async Task<Setup> ArrangeAsync()
    {
        await using var db = database.CreateContext();

        return new Setup((await TestData.PublishedReviewAsync(db)).Id, (await TestData.UserAsync(db)).Id, (await TestData.UserAsync(db)).Id);
    }

    private async Task<CommentDetails> CommentAsync(Guid reviewId, Guid userId, string text, Guid? parentId = null)
    {
        await using var db = database.CreateContext();

        return await new ReviewCommentService(db).CreateAsync(userId, reviewId, parentId, text);
    }

    private async Task RemoveAsync(Guid commentId, Guid userId, bool isStaff = false)
    {
        await using var db = database.CreateContext();
        await new ReviewCommentService(db).RemoveAsync(commentId, userId, isStaff);
    }

    private async Task<CommentVotes> VoteAsync(Guid userId, Guid commentId, VoteType? vote)
    {
        await using var db = database.CreateContext();

        return await new ReviewCommentService(db).SetVoteAsync(userId, commentId, vote);
    }

    private async Task<IReadOnlyList<CommentThread>> ThreadsAsync(Guid reviewId, Guid? viewerId = null, ContentSort sort = ContentSort.Newest)
    {
        await using var db = database.CreateContext();

        return await new ReviewCommentService(db).GetThreadsAsync(reviewId, viewerId, sort: sort);
    }

    private async Task DeleteUserAsync(Guid userId)
    {
        await using var db = database.CreateContext();
        (await new UserService(db).DeleteAsync(userId)).ShouldBeTrue();
    }
}
