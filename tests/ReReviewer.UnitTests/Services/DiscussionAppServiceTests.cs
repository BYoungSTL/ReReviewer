using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Services;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.UnitTests.Services;

// Голоса за отзывы и комментарии: проверка ввода и сборка ViewModel.
public class DiscussionAppServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid ReviewId = Guid.NewGuid();

    private readonly IReviewVoteService _votes = Substitute.For<IReviewVoteService>();
    private readonly IReviewCommentService _comments = Substitute.For<IReviewCommentService>();

    #region Голоса за отзыв

    [Theory]
    [InlineData("Like", VoteType.Like)]
    [InlineData("dislike", VoteType.Dislike)]
    public async Task VoteAsync_ParsesVote_AndReturnsReactions(string vote, VoteType expected)
    {
        _votes.GetReactionsAsync(default!, default).ReturnsForAnyArgs((IReadOnlyList<ReviewReactions>)[new(ReviewId, 3, 1, 5, expected)]);

        var result = await new ReviewVoteAppService(_votes).VoteAsync(UserId, ReviewId, new() { Vote = vote });

        (result.ReviewId, result.LikeCount, result.DislikeCount, result.CommentCount, result.MyVote)
            .ShouldBe((ReviewId, 3, 1, 5, expected.ToString()));
        await _votes.Received(1).SetVoteAsync(UserId, ReviewId, expected, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("Love")]
    public async Task VoteAsync_UnknownVote_ThrowsBeforeCallingService(string vote)
    {
        var exception = await Should.ThrowAsync<ValidationException>(
            () => new ReviewVoteAppService(_votes).VoteAsync(UserId, ReviewId, new() { Vote = vote }));

        exception.Message.ShouldBe($"Unknown vote '{vote}'. Allowed: Like, Dislike.");
        await _votes.DidNotReceiveWithAnyArgs().SetVoteAsync(default, default, default, default);
    }

    [Fact]
    public async Task GetReactionsAsync_RemovesDuplicates_AndLimitsCount()
    {
        _votes.GetReactionsAsync(default!, default).ReturnsForAnyArgs((IReadOnlyList<ReviewReactions>)[]);
        var service = new ReviewVoteAppService(_votes);

        await service.GetReactionsAsync([ReviewId, ReviewId], null);
        await _votes.Received(1).GetReactionsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1), null, Arg.Any<CancellationToken>());

        (await service.GetReactionsAsync([], null)).ShouldBeEmpty();
        await Should.ThrowAsync<ValidationException>(
            () => service.GetReactionsAsync(Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToList(), null));
    }

    #endregion

    #region Комментарии

    [Fact]
    public async Task AddCommentAsync_TrimsText()
    {
        _comments.CreateAsync(default, default, default, default!).ReturnsForAnyArgs(Details(UserId));

        var result = await new ReviewCommentAppService(_comments).AddCommentAsync(UserId, new() { ReviewId = ReviewId, Text = "  Привет  " });

        result.CanDelete.ShouldBeTrue();
        await _comments.Received(1).CreateAsync(UserId, ReviewId, null, "Привет", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, "Comment text must not be empty.")]
    [InlineData(2001, "Comment text must be at most 2000 characters long.")]
    public async Task AddCommentAsync_InvalidText_ThrowsBeforeCallingService(int length, string message)
    {
        var exception = await Should.ThrowAsync<ValidationException>(
            () => new ReviewCommentAppService(_comments).AddCommentAsync(UserId, new() { ReviewId = ReviewId, Text = new string('x', length) }));

        exception.Message.ShouldBe(message);
        await _comments.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default, default!);
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, true, false)]
    public async Task GetCommentsAsync_CanDelete_OwnOrStaff_ButNotDeleted(bool own, bool isStaff, bool deleted, bool expected)
    {
        var comment = Details(deleted ? null : Guid.NewGuid()) with { IsDeleted = deleted };
        _comments.GetThreadsAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<CommentThread>)[new(comment, [])]);

        var page = await new ReviewCommentAppService(_comments)
            .GetCommentsAsync(ReviewId, own ? comment.UserId ?? UserId : UserId, isStaff);

        page.Items.Single().CanDelete.ShouldBe(expected);
    }

    // У гостя нет Id, а у удалённого комментария — автора: два null — не «свой комментарий».
    [Fact]
    public async Task GetCommentsAsync_Guest_CannotDelete()
    {
        _comments.GetThreadsAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<CommentThread>)[new(Details(null), [])]);

        var page = await new ReviewCommentAppService(_comments).GetCommentsAsync(ReviewId, null, isStaff: false);

        page.Items.Single().CanDelete.ShouldBeFalse();
    }

    [Theory]
    [InlineData(0, 1000, 0, 100, 1, 100)]
    [InlineData(3, 10, 20, 10, 3, 10)]
    public async Task GetCommentsAsync_NormalizesPaging(int page, int pageSize, int skip, int take, int expectedPage, int expectedSize)
    {
        _comments.GetThreadsAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<CommentThread>)[]);
        _comments.CountThreadsAsync(ReviewId, Arg.Any<CancellationToken>()).Returns(42);

        var result = await new ReviewCommentAppService(_comments).GetCommentsAsync(ReviewId, null, false, page, pageSize);

        (result.Page, result.PageSize, result.TotalCount).ShouldBe((expectedPage, expectedSize, 42));
        await _comments.Received(1).GetThreadsAsync(ReviewId, null, skip, take, ContentSort.Newest, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCommentsAsync_PassesSort()
    {
        _comments.GetThreadsAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<CommentThread>)[]);

        await new ReviewCommentAppService(_comments).GetCommentsAsync(ReviewId, UserId, false, sort: "LIKES");

        await _comments.Received(1).GetThreadsAsync(ReviewId, UserId, 0, 20, ContentSort.Likes, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCommentsAsync_UnknownSort_Throws_WithoutQuery()
    {
        await Should.ThrowAsync<ValidationException>(() => new ReviewCommentAppService(_comments).GetCommentsAsync(ReviewId, null, false, sort: "top"));

        await _comments.DidNotReceiveWithAnyArgs().GetThreadsAsync(default, default);
    }

    #endregion

    private static CommentDetails Details(Guid? userId) =>
        new(Guid.NewGuid(), ReviewId, null, userId, "user", null, null, "Текст", DateTime.UtcNow, false, 0, 0, null);
}
