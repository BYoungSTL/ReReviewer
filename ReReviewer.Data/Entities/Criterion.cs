using ReReviewer.Data.Entities.BaseEntity;

namespace ReReviewer.Data.Entities;

// Критерий, по которому читатель оценивает обзорщика процентом от 0 до 100. Все критерии обязательны в каждом отзыве
// и всегда видны в рейтинге обзорщика.
public class Criterion : Entity<int>
{
    public string Title { get; set; } = string.Empty;

    // Название на английском. Null — перевода нет, и на английском сайте показывается Title.
    public string? TitleEn { get; set; }

    #region Virtual Properties

    public virtual ICollection<ReviewCriterionScore> Scores { get; set; } = [];

    #endregion
}
