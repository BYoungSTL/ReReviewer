using ReReviewer.Data.Entities.BaseEntity;

namespace ReReviewer.Data.Entities;

// Обложка новости, Id совпадает с Id новости. Отдельная таблица, как у аватарок (UserAvatar): байты картинки
// не загружаются вместе со списком новостей.
public class NewsCover : Entity<Guid>
{
    public byte[] Content { get; set; } = [];
    public string ContentType { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}
