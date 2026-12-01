using ReReviewer.Data.Entities.BaseEntity;
using ReReviewer.Data.Entities.Enums;

namespace ReReviewer.Data.Entities;

// Лайк или дизлайк комментария. Правила те же, что у голоса за отзыв (ReviewVote).
public class ReviewCommentVote : Entity<Guid>
{
    public Guid CommentId { get; set; }
    public Guid UserId { get; set; }
    public VoteType Type { get; set; }
    public DateTime CreatedAt { get; set; }

    #region Virtual Properties

    public virtual ReviewComment Comment { get; set; } = null!;
    public virtual User User { get; set; } = null!;

    #endregion
}
