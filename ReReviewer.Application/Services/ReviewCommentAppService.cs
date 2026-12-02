using ReReviewer.Application.Interfaces;
using ReReviewer.Application.Services.Base;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Application.Services;

// Здесь — проверка ввода и сборка ViewModel. Опубликован ли отзыв, можно ли ответить и удалить — проверяет
// IReviewCommentService.
public class ReviewCommentAppService(IReviewCommentService commentService) : IReviewCommentAppService
{
    // Как у ReviewComments в базе.
    private const int MaxTextLength = 2000;
    private const int MaxPageSize = 100;

    public async Task<ReviewCommentViewModel> AddCommentAsync(Guid userId, NewCommentViewModel comment)
    {
        var text = InputValidation.MaxLength(InputValidation.RequiredText(comment.Text, "Comment text"), MaxTextLength, "Comment text");

        var saved = await commentService.CreateAsync(userId, comment.ReviewId, comment.ParentId, text);

        return ToViewModel(saved, userId, isStaff: false);
    }

    public async Task DeleteCommentAsync(Guid commentId, Guid userId, bool isStaff) =>
        await commentService.RemoveAsync(commentId, userId, isStaff);

    public async Task<PagedViewModel<ReviewCommentViewModel>> GetCommentsAsync(
        Guid reviewId, Guid? viewerId, bool isStaff, int page = 1, int pageSize = 20, string? sort = null)
    {
        var order = InputValidation.ParseSort(sort);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var threads = await commentService.GetThreadsAsync(reviewId, viewerId, (page - 1) * pageSize, pageSize, order);
        var totalCount = await commentService.CountThreadsAsync(reviewId);

        return new()
        {
            Items = threads.Select(t => ToViewModel(t, viewerId, isStaff)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<CommentVotesViewModel> VoteAsync(Guid userId, Guid commentId, VoteViewModel vote) =>
        ToViewModel(await commentService.SetVoteAsync(userId, commentId, InputValidation.ParseVote(vote.Vote)));

    public async Task<CommentVotesViewModel> ClearVoteAsync(Guid userId, Guid commentId) =>
        ToViewModel(await commentService.SetVoteAsync(userId, commentId, null));

    private static ReviewCommentViewModel ToViewModel(CommentThread thread, Guid? viewerId, bool isStaff)
    {
        var comment = ToViewModel(thread.Comment, viewerId, isStaff);
        comment.Replies = thread.Replies.Select(r => ToViewModel(r, viewerId, isStaff)).ToList();

        return comment;
    }

    private static ReviewCommentViewModel ToViewModel(CommentDetails comment, Guid? viewerId, bool isStaff) =>
        new()
        {
            Id = comment.Id,
            ReviewId = comment.ReviewId,
            ParentId = comment.ParentId,
            IsDeleted = comment.IsDeleted,
            UserId = comment.UserId,
            UserName = comment.UserName,
            UserReviewerId = comment.UserReviewerId,
            UserAvatarUpdatedAt = comment.UserAvatarUpdatedAt,
            Text = comment.Text,
            CreatedAt = comment.CreatedAt,
            LikeCount = comment.LikeCount,
            DislikeCount = comment.DislikeCount,
            MyVote = comment.MyVote?.ToString(),
            CanDelete = !comment.IsDeleted && (isStaff || (viewerId is not null && comment.UserId == viewerId))
        };

    private static CommentVotesViewModel ToViewModel(CommentVotes votes) =>
        new()
        {
            CommentId = votes.CommentId,
            LikeCount = votes.LikeCount,
            DislikeCount = votes.DislikeCount,
            MyVote = votes.MyVote?.ToString()
        };
}
