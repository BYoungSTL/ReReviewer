using ReReviewer.Data.Entities.Enums;

namespace ReReviewer.Data.Models;

// Голоса и число комментариев отзыва. MyVote — голос того, кто смотрит; у гостя всегда null.
public record ReviewReactions(
    Guid ReviewId,
    int LikeCount,
    int DislikeCount,
    int CommentCount,
    VoteType? MyVote);

public record CommentVotes(
    Guid CommentId,
    int LikeCount,
    int DislikeCount,
    VoteType? MyVote);

// Комментарий вместе с автором и голосами. У удалённого (IsDeleted) нет ни автора, ни текста.
// UserName — как у автора отзыва: у аккаунта, привязанного к профилю обзорщика, — имя профиля.
public record CommentDetails(
    Guid Id,
    Guid ReviewId,
    Guid? ParentId,
    Guid? UserId,
    string? UserName,
    Guid? UserReviewerId,
    DateTime? UserAvatarUpdatedAt,
    string Text,
    DateTime CreatedAt,
    bool IsDeleted,
    int LikeCount,
    int DislikeCount,
    VoteType? MyVote);

// Комментарий верхнего уровня и ответы на него, от старых к новым.
public record CommentThread(
    CommentDetails Comment,
    IReadOnlyList<CommentDetails> Replies);
