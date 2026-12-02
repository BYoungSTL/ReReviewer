using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data;
using ReReviewer.Data.CRUD;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Models;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Data;

[Collection(DatabaseCollection.Name)]
public class ReviewVoteServiceTests(DatabaseFixture database)
{
    [Fact]
    public async Task SetVoteAsync_SetsChangesAndClearsSingleVote()
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);
        var voter = await TestData.UserAsync(db);
        var service = new ReviewVoteService(db);

        await service.SetVoteAsync(voter.Id, review.Id, VoteType.Like);
        (await ReactionsAsync(review.Id, voter.Id)).ShouldBe(new ReviewReactions(review.Id, 1, 0, 0, VoteType.Like));

        await service.SetVoteAsync(voter.Id, review.Id, VoteType.Dislike);
        (await ReactionsAsync(review.Id, voter.Id)).ShouldBe(new ReviewReactions(review.Id, 0, 1, 0, VoteType.Dislike));

        await service.SetVoteAsync(voter.Id, review.Id, VoteType.Dislike);
        (await ReactionsAsync(review.Id, voter.Id)).ShouldBe(new ReviewReactions(review.Id, 0, 1, 0, VoteType.Dislike));

        await service.SetVoteAsync(voter.Id, review.Id, null);
        await service.SetVoteAsync(voter.Id, review.Id, null);
        (await ReactionsAsync(review.Id, voter.Id)).ShouldBe(new ReviewReactions(review.Id, 0, 0, 0, null));
    }

    [Fact]
    public async Task GetReactionsAsync_CountsEveryone_AndShowsOnlyViewersVote()
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);
        var first = await TestData.UserAsync(db);
        var second = await TestData.UserAsync(db);
        var service = new ReviewVoteService(db);
        await service.SetVoteAsync(first.Id, review.Id, VoteType.Like);
        await service.SetVoteAsync(second.Id, review.Id, VoteType.Dislike);

        (await ReactionsAsync(review.Id, first.Id)).MyVote.ShouldBe(VoteType.Like);
        (await ReactionsAsync(review.Id, second.Id)).MyVote.ShouldBe(VoteType.Dislike);
        (await ReactionsAsync(review.Id, null)).ShouldBe(new ReviewReactions(review.Id, 1, 1, 0, null));
    }

    [Fact]
    public async Task SetVoteAsync_OwnReview_ThrowsValidation()
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);

        var exception = await Should.ThrowAsync<ValidationException>(
            () => new ReviewVoteService(db).SetVoteAsync(review.UserId, review.Id, VoteType.Like));

        exception.Message.ShouldBe("You cannot vote for your own review.");
    }

    [Theory]
    [InlineData(ReviewStatus.Pending)]
    [InlineData(ReviewStatus.Rejected)]
    public async Task UnpublishedReview_CannotBeVotedFor_AndHasNoReactions(ReviewStatus status)
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);
        var voter = await TestData.UserAsync(db);
        var service = new ReviewVoteService(db);
        await service.SetVoteAsync(voter.Id, review.Id, VoteType.Like);
        await db.Reviews.Where(r => r.Id == review.Id).ExecuteUpdateAsync(r => r.SetProperty(x => x.Status, status));

        (await Should.ThrowAsync<KeyNotFoundException>(() => service.SetVoteAsync(voter.Id, review.Id, VoteType.Dislike)))
            .Message.ShouldBe("Review not found.");
        (await service.GetReactionsAsync([review.Id], voter.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeletingReview_RemovesItsVotes()
    {
        await using var db = database.CreateContext();
        var review = await TestData.PublishedReviewAsync(db);
        await new ReviewVoteService(db).SetVoteAsync((await TestData.UserAsync(db)).Id, review.Id, VoteType.Like);

        await using (var other = database.CreateContext())
            await new ReviewService(other).DeleteOwnAsync(review.Id, review.UserId);

        await using var check = database.CreateContext();
        (await check.ReviewVotes.AnyAsync(v => v.ReviewId == review.Id)).ShouldBeFalse();
    }

    #region Порядок отзывов

    // Лайки считаются без дизлайков: у middle голосов «за» больше, хотя «против» столько же. Неопубликованных в списке нет.
    [Fact]
    public async Task PublishedByReviewer_SortsByDateOrLikes()
    {
        await using var db = database.CreateContext();
        var reviewer = await TestData.ReviewerAsync(db);
        var oldest = await SaveReviewAsync(db, (await TestData.UserAsync(db)).Id, reviewer.Id, day: 1);
        var middle = await SaveReviewAsync(db, (await TestData.UserAsync(db)).Id, reviewer.Id, day: 2);
        var newest = await SaveReviewAsync(db, (await TestData.UserAsync(db)).Id, reviewer.Id, day: 3);
        await SaveReviewAsync(db, (await TestData.UserAsync(db)).Id, reviewer.Id, day: 4, ReviewStatus.Pending);
        var voters = new List<Guid>();
        for (var i = 0; i < 4; i++)
            voters.Add((await TestData.UserAsync(db)).Id);
        var votes = new ReviewVoteService(db);
        await votes.SetVoteAsync(voters[0], middle, VoteType.Like);
        await votes.SetVoteAsync(voters[1], middle, VoteType.Like);
        await votes.SetVoteAsync(voters[2], middle, VoteType.Dislike);
        await votes.SetVoteAsync(voters[3], middle, VoteType.Dislike);
        await votes.SetVoteAsync(voters[0], oldest, VoteType.Like);

        await using var check = database.CreateContext();
        var service = new ReviewService(check);
        async Task<Guid[]> Ids(ContentSort sort, int skip = 0, int take = 20) =>
            (await service.GetPublishedByReviewerAsync(reviewer.Id, skip, take, sort)).Select(r => r.Id).ToArray();

        (await Ids(ContentSort.Newest)).ShouldBe([newest, middle, oldest]);
        (await Ids(ContentSort.Oldest)).ShouldBe([oldest, middle, newest]);
        (await Ids(ContentSort.Likes)).ShouldBe([middle, oldest, newest]);
        (await Ids(ContentSort.Likes, skip: 1, take: 1)).ShouldBe([oldest]);
    }

    // Среди отзывов без лайков — новые сверху.
    [Fact]
    public async Task PublishedByUser_SortsByLikes_ThenNewest()
    {
        await using var db = database.CreateContext();
        var author = await TestData.UserAsync(db);
        var voter = await TestData.UserAsync(db);
        var liked = await SaveReviewAsync(db, author.Id, (await TestData.ReviewerAsync(db)).Id, day: 1);
        var older = await SaveReviewAsync(db, author.Id, (await TestData.ReviewerAsync(db)).Id, day: 2);
        var newer = await SaveReviewAsync(db, author.Id, (await TestData.ReviewerAsync(db)).Id, day: 3);
        await new ReviewVoteService(db).SetVoteAsync(voter.Id, liked, VoteType.Like);

        await using var check = database.CreateContext();
        var service = new ReviewService(check);

        (await service.GetPublishedByUserAsync(author.Id, sort: ContentSort.Likes)).Select(r => r.Id).ShouldBe([liked, newer, older]);
        (await service.GetPublishedByUserAsync(author.Id, sort: ContentSort.Oldest)).Select(r => r.Id).ShouldBe([liked, older, newer]);
    }

    #endregion

    // Отзыв сразу в базу, с датой создания: порядок по дате не зависит от скорости теста.
    private static async Task<Guid> SaveReviewAsync(
        ReReviewerDbContext db, Guid userId, Guid reviewerId, int day, ReviewStatus status = ReviewStatus.Published)
    {
        var review = new Review
        {
            UserId = userId,
            ReviewerId = reviewerId,
            Text = "Text",
            Score = 7,
            Status = status,
            CreatedAt = new DateTime(2026, 1, day, 12, 0, 0, DateTimeKind.Utc)
        };
        db.Reviews.Add(review);
        await db.SaveChangesAsync();

        return review.Id;
    }

    private async Task<ReviewReactions> ReactionsAsync(Guid reviewId, Guid? viewerId)
    {
        await using var db = database.CreateContext();

        return (await new ReviewVoteService(db).GetReactionsAsync([reviewId], viewerId)).Single();
    }
}
