namespace ReReviewer.Data.Models;

// Заголовки и тексты новости, уже проверенные (NewsAppService). Английские — оба или ни одного.
public record NewsInput(string Title, string? TitleEn, string Text, string? TextEn);

// Картинка обложки: тип определён по содержимому файла.
public record NewsCoverInput(byte[] Content, string ContentType);
