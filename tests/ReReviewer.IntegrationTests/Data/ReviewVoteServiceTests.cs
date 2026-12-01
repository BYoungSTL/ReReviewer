using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD;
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

    private async Task<ReviewReactions> ReactionsAsync(Guid reviewId, Guid? viewerId)
    {
        await using var db = database.CreateContext();

        return (await new ReviewVoteService(db).GetReactionsAsync([reviewId], viewerId)).Single();
    }
}
