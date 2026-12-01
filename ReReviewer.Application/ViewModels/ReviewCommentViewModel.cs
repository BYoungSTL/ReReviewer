namespace ReReviewer.Application.ViewModels;

// Новый комментарий. Автора контроллер берёт из токена.
public class NewCommentViewModel
{
    public Guid ReviewId { get; set; }

    // Null — комментарий верхнего уровня, иначе ответ на него. Ответить на ответ нельзя: уровень один.
    public Guid? ParentId { get; set; }

    public string Text { get; set; } = string.Empty;
}

// Комментарий к отзыву, только для чтения.
public class ReviewCommentViewModel
{
    public Guid Id { get; set; }
    public Guid ReviewId { get; set; }
    public Guid? ParentId { get; set; }

    // Удалённый комментарий остаётся в обсуждении, пока на него есть ответы. Автора и текста у него нет.
    public bool IsDeleted { get; set; }

    public Guid? UserId { get; set; }

    // Как у автора отзыва: у аккаунта, привязанного к профилю обзорщика, — имя профиля, и ведёт оно на профиль.
    public string? UserName { get; set; }
    public Guid? UserReviewerId { get; set; }
    public DateTime? UserAvatarUpdatedAt { get; set; }

    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public int LikeCount { get; set; }
    public int DislikeCount { get; set; }

    // Голос того, кто смотрит: Like, Dislike или null.
    public string? MyVote { get; set; }

    // Может ли тот, кто смотрит, удалить комментарий: автор — свой, модератор — любой.
    public bool CanDelete { get; set; }

    // Ответы, от старых к новым. У самих ответов список пуст.
    public List<ReviewCommentViewModel> Replies { get; set; } = [];
}
