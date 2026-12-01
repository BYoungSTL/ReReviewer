using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces.Base;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.Interfaces;

public interface IReviewVoteService : IBaseService<ReviewVote, Guid>
{
    // vote = null снимает голос.
    public Task SetVoteAsync(Guid userId, Guid reviewId, VoteType? vote, CancellationToken cancellationToken = default);

    // Только по опубликованным отзывам: остальных в ответе нет.
    public Task<IReadOnlyList<ReviewReactions>> GetReactionsAsync(
        IReadOnlyCollection<Guid> reviewIds, Guid? viewerId, CancellationToken cancellationToken = default);
}
