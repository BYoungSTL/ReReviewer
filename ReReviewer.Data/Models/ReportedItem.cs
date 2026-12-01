using ReReviewer.Data.Entities.Enums;

namespace ReReviewer.Data.Models;

// Строка очереди жалоб: то, на что пожаловались, и все ждущие решения жалобы на это, от старых к новым.
// Id — первая из них: решение по ней — решение по всем. ReviewerId и ReviewerName — обзорщик, под отзывом о котором это
// видно; у аватарки их нет. Text — текст отзыва или комментария. Author* — автор или владелец аватарки.
public record ReportedItem(
    Guid Id,
    ReportTarget Target,
    Guid TargetId,
    Guid? AuthorId,
    string? AuthorName,
    Guid? AuthorReviewerId,
    DateTime? AuthorAvatarUpdatedAt,
    Guid? ReviewerId,
    string? ReviewerName,
    string? Text,
    IReadOnlyList<ReportDetails> Reports);

public record ReportDetails(
    Guid Id,
    ReportReason Reason,
    string? Text,
    string ReporterName,
    DateTime CreatedAt);
