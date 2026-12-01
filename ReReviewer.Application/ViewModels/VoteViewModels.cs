namespace ReReviewer.Application.ViewModels;

// Голос за отзыв или комментарий.
public class VoteViewModel
{
    // Like или Dislike.
    public string Vote { get; set; } = string.Empty;
}

// Голоса и число комментариев опубликованного отзыва.
public class ReviewReactionsViewModel
{
    public Guid ReviewId { get; set; }
    public int LikeCount { get; set; }
    public int DislikeCount { get; set; }
    public int CommentCount { get; set; }

    // Голос того, кто смотрит: Like, Dislike или null. У гостя всегда null.
    public string? MyVote { get; set; }
}

public class CommentVotesViewModel
{
    public Guid CommentId { get; set; }
    public int LikeCount { get; set; }
    public int DislikeCount { get; set; }
    public string? MyVote { get; set; }
}
