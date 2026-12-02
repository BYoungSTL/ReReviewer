using ReReviewer.Data.Entities.BaseEntity;
using ReReviewer.Data.Entities.Enums;

namespace ReReviewer.Data.Entities;

// Жалоба пользователя на отзыв, комментарий или аватарку: заполнена ровно одна из ссылок. Один пользователь жалуется
// на одно и то же один раз, даже если жалобу отклонили.
// Жалоба живёт, пока живёт то, на что жалуются: снятый с публикации или исправленный отзыв, удалённый комментарий,
// заменённая или убранная аватарка забирают свои жалобы с собой. Поэтому модератор решает только о том, что видно сейчас.
public class Report : Entity<Guid>
{
    public Guid ReporterId { get; set; }

    public Guid? ReviewId { get; set; }
    public Guid? CommentId { get; set; }
    public Guid? AvatarUserId { get; set; }

    public ReportReason Reason { get; set; }
    public string? Text { get; set; }
    public DateTime CreatedAt { get; set; }

    // Null — ждёт модератора. Отклонённая жалоба остаётся, чтобы её нельзя было подать ещё раз.
    public DateTime? DismissedAt { get; set; }

    #region Virtual Properties

    public virtual User Reporter { get; set; } = null!;
    public virtual Review? Review { get; set; }
    public virtual ReviewComment? Comment { get; set; }
    public virtual User? AvatarUser { get; set; }

    #endregion
}
