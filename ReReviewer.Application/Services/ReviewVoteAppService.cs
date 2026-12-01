using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Interfaces;
using ReReviewer.Application.Services.Base;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Application.Services;

// Здесь — проверка ввода и сборка ViewModel. Опубликован ли отзыв и не свой ли он — проверяет IReviewVoteService.
public class ReviewVoteAppService(IReviewVoteService voteService) : IReviewVoteAppService
{
    // Как наибольшая страница отзывов: больше отзывов на экране сразу не бывает.
    private const int MaxReviews = 100;

    public async Task<ReviewReactionsViewModel> VoteAsync(Guid userId, Guid reviewId, VoteViewModel vote) =>
        await SetVoteAsync(userId, reviewId, InputValidation.ParseVote(vote.Vote));

    public async Task<ReviewReactionsViewModel> ClearVoteAsync(Guid userId, Guid reviewId) =>
        await SetVoteAsync(userId, reviewId, null);

    public async Task<List<ReviewReactionsViewModel>> GetReactionsAsync(IReadOnlyCollection<Guid> reviewIds, Guid? viewerId)
    {
        var ids = reviewIds.Distinct().ToList();
        if (ids.Count > MaxReviews)
            throw new ValidationException($"At most {MaxReviews} reviews can be requested at once.");
        if (ids.Count == 0)
            return [];

        var reactions = await voteService.GetReactionsAsync(ids, viewerId);

        return reactions.Select(ToViewModel).ToList();
    }

    private async Task<ReviewReactionsViewModel> SetVoteAsync(Guid userId, Guid reviewId, VoteType? vote)
    {
        await voteService.SetVoteAsync(userId, reviewId, vote);
        var reactions = await voteService.GetReactionsAsync([reviewId], userId);

        return reactions.Select(ToViewModel).FirstOrDefault()
            ?? throw new KeyNotFoundException("Review not found.");
    }

    private static ReviewReactionsViewModel ToViewModel(ReviewReactions reactions) =>
        new()
        {
            ReviewId = reactions.ReviewId,
            LikeCount = reactions.LikeCount,
            DislikeCount = reactions.DislikeCount,
            CommentCount = reactions.CommentCount,
            MyVote = reactions.MyVote?.ToString()
        };
}
