namespace ReReviewer.Data.Models;

// Порядок отзывов и комментариев в списках. Likes — по числу лайков (дизлайки не вычитаются), среди равных — новые сверху.
public enum ContentSort
{
    Newest,
    Oldest,
    Likes
}
