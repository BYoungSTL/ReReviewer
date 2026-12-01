using ReReviewer.Data.Entities.BaseEntity;
using ReReviewer.Data.Entities.Enums;

namespace ReReviewer.Data.Entities;

// Лайк или дизлайк отзыва. Один пользователь голосует за отзыв один раз, голос можно сменить или снять.
public class ReviewVote : Entity<Guid>
{
    public Guid ReviewId { get; set; }
    public Guid UserId { get; set; }
    public VoteType Type { get; set; }
    public DateTime CreatedAt { get; set; }

    #region Virtual Properties

    public virtual Review Review { get; set; } = null!;
    public virtual User User { get; set; } = null!;

    #endregion
}
