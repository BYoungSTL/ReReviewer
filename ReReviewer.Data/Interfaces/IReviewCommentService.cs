using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces.Base;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.Interfaces;

public interface IReviewCommentService : IBaseService<ReviewComment, Guid>
{
    public Task<CommentDetails> CreateAsync(Guid userId, Guid reviewId, Guid? parentId, string text, CancellationToken cancellationToken = default);

    // Автор удаляет свой комментарий, модератор (isStaff) — любой.
    public Task RemoveAsync(Guid commentId, Guid userId, bool isStaff, CancellationToken cancellationToken = default);

    // Комментарии верхнего уровня в порядке sort, у каждого ответы от старых к новым.
    public Task<IReadOnlyList<CommentThread>> GetThreadsAsync(
        Guid reviewId, Guid? viewerId, int skip = 0, int take = 20, ContentSort sort = ContentSort.Newest,
        CancellationToken cancellationToken = default);
    public Task<int> CountThreadsAsync(Guid reviewId, CancellationToken cancellationToken = default);

    // vote = null снимает голос.
    public Task<CommentVotes> SetVoteAsync(Guid userId, Guid commentId, VoteType? vote, CancellationToken cancellationToken = default);
}
