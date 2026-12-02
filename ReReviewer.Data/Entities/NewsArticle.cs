using ReReviewer.Data.Entities.BaseEntity;

namespace ReReviewer.Data.Entities;

// Новость сайта. Публикуют её администраторы и модераторы, видна она сразу. Русские заголовок и текст обязательны,
// английские — нет: без перевода английская версия сайта показывает русские.
public class NewsArticle : Entity<Guid>
{
    public string Title { get; set; } = string.Empty;
    public string? TitleEn { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? TextEn { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Когда загружена обложка (по нему сайт меняет адрес картинки); null — обложки нет. Сама картинка — в NewsCover.
    public DateTime? CoverUpdatedAt { get; set; }
}
