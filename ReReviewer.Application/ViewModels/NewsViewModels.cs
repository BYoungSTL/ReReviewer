namespace ReReviewer.Application.ViewModels;

// Новость сайта. Английские заголовок и текст есть, только если их заполнили: иначе английская версия сайта
// показывает русские. CoverUpdatedAt — версия обложки для её адреса, null — обложки нет.
public class NewsArticleViewModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? TitleEn { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? TextEn { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? CoverUpdatedAt { get; set; }
}

// Форма новости (multipart/form-data): тексты, а картинка обложки — отдельным файлом cover.
// Поля необязательны для привязки модели: обязательность и длины проверяет NewsAppService, с понятными сообщениями.
public class NewsArticleFormViewModel
{
    public string? Title { get; set; }
    public string? TitleEn { get; set; }
    public string? Text { get; set; }
    public string? TextEn { get; set; }

    // При правке без нового файла: убрать прежнюю обложку.
    public bool RemoveCover { get; set; }
}

public class NewsCoverViewModel
{
    public byte[] Content { get; set; } = [];
    public string ContentType { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}
