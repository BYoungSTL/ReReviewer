using ReReviewer.Application.ViewModels;

namespace ReReviewer.Application.Interfaces;

public interface IReviewCommentAppService
{
    public Task<ReviewCommentViewModel> AddCommentAsync(Guid userId, NewCommentViewModel comment);
    public Task DeleteCommentAsync(Guid commentId, Guid userId, bool isStaff);

    // Страница — комментарии верхнего уровня, каждый со всеми ответами. viewerId = null — гость.
    // sort — Newest, Oldest или Likes без учёта регистра; null — Newest.
    public Task<PagedViewModel<ReviewCommentViewModel>> GetCommentsAsync(
        Guid reviewId, Guid? viewerId, bool isStaff, int page = 1, int pageSize = 20, string? sort = null);

    public Task<CommentVotesViewModel> VoteAsync(Guid userId, Guid commentId, VoteViewModel vote);
    public Task<CommentVotesViewModel> ClearVoteAsync(Guid userId, Guid commentId);
}
