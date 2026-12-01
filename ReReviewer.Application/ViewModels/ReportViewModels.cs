namespace ReReviewer.Application.ViewModels;

// Новая жалоба. Автора контроллер берёт из токена.
public class NewReportViewModel
{
    // Review, Comment или Avatar. Жалоба на пользователя — это жалоба на его аватарку.
    public string Target { get; set; } = string.Empty;

    // Id отзыва, комментария или пользователя — владельца аватарки.
    public Guid TargetId { get; set; }

    // Spam, Abuse, Inappropriate или Other. Для Other нужен текст.
    public string Reason { get; set; } = string.Empty;
    public string? Text { get; set; }
}

// Строка очереди жалоб: то, на что пожаловались, и все ждущие решения жалобы на это.
public class ReportedItemViewModel
{
    // Id первой из жалоб: решение по ней — решение по всем жалобам на это.
    public Guid Id { get; set; }

    public string Target { get; set; } = string.Empty;
    public Guid TargetId { get; set; }

    // Автор отзыва или комментария либо владелец аватарки.
    public Guid? AuthorId { get; set; }
    public string? AuthorName { get; set; }
    public Guid? AuthorReviewerId { get; set; }
    public DateTime? AuthorAvatarUpdatedAt { get; set; }

    // Обзорщик, на странице которого виден отзыв или комментарий. У аватарки — null.
    public Guid? ReviewerId { get; set; }
    public string? ReviewerName { get; set; }

    // Текст отзыва или комментария. У аватарки — null.
    public string? Text { get; set; }

    // От старых к новым.
    public List<ReportViewModel> Reports { get; set; } = [];
}

public class ReportViewModel
{
    public Guid Id { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Text { get; set; }
    public string ReporterName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
