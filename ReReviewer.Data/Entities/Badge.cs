using ReReviewer.Data.Entities.BaseEntity;

namespace ReReviewer.Data.Entities;

public class Badge : Entity<int>
{
    public string Title { get; set; } = string.Empty;

    // Название на английском. Null — перевода нет, и на английском сайте показывается Title.
    public string? TitleEn { get; set; }

    #region Virtual Properties

    public virtual ICollection<ReviewerBadge> Reviewers { get; set; } = [];

    #endregion
}