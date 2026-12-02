using ReReviewer.Data.Entities.BaseEntity;

namespace ReReviewer.Data.Entities;

// Комментарий к отзыву. Виден сразу, без модерации; автор может удалить свой, модератор — любой.
// Ответы — один уровень: ParentId указывает на комментарий верхнего уровня того же отзыва.
// Удалённый комментарий, на который есть ответы, остаётся местом в обсуждении: без текста и автора (DeletedAt).
public class ReviewComment : Entity<Guid>
{
    public Guid ReviewId { get; set; }

    // Null — комментарий верхнего уровня.
    public Guid? ParentId { get; set; }

    // Null — только у удалённого.
    public Guid? UserId { get; set; }

    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    #region Virtual Properties

    public virtual Review Review { get; set; } = null!;
    public virtual ReviewComment? Parent { get; set; }
    public virtual User? User { get; set; }

    public virtual ICollection<ReviewComment> Replies { get; set; } = [];
    public virtual ICollection<ReviewCommentVote> Votes { get; set; } = [];
    public virtual ICollection<Report> Reports { get; set; } = [];

    #endregion
}
