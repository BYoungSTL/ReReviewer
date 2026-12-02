using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD.Base;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.CRUD;

// Комментируют и читают обсуждение только у опубликованных отзывов. Когда отзыв после правки уходит на модерацию,
// обсуждение скрывается вместе с ним и возвращается после одобрения.
public class ReviewCommentService(ReReviewerDbContext context)
    : BaseService<ReviewComment, Guid>(context), IReviewCommentService
{
    private const int MaxPageSize = 100;

    public async Task<CommentDetails> CreateAsync(
        Guid userId, Guid reviewId, Guid? parentId, string text, CancellationToken cancellationToken = default)
    {
        await EnsurePublishedAsync(reviewId, cancellationToken);
        if (parentId is { } id)
            await EnsureCanReplyAsync(id, reviewId, cancellationToken);

        var comment = new ReviewComment { ReviewId = reviewId, ParentId = parentId, UserId = userId, Text = text };
        await AddAsync(comment, cancellationToken);

        return await Details(Set.Where(c => c.Id == comment.Id), userId).SingleAsync(cancellationToken);
    }

    // Ответы других людей не пропадают: комментарий с ответами теряет текст, автора и голоса, но остаётся местом в
    // обсуждении. Такое место убирается вместе с последним ответом.
    public async Task RemoveAsync(Guid commentId, Guid userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var comment = await Set.FirstOrDefaultAsync(c => c.Id == commentId && c.DeletedAt == null, cancellationToken)
            ?? throw new KeyNotFoundException("Comment not found.");
        if (comment.UserId != userId && !isStaff)
            throw new UnauthorizedAccessException("Only the author or a moderator can delete this comment.");

        if (await Set.AnyAsync(c => c.ParentId == commentId, cancellationToken))
        {
            Context.ReviewCommentVotes.RemoveRange(comment.Votes.ToList());
            Context.Reports.RemoveRange(comment.Reports.ToList());
            comment.UserId = null;
            comment.Text = string.Empty;
            comment.DeletedAt = DateTime.UtcNow;
        }
        else
        {
            // До Remove: у записи, помеченной на удаление, EF уже не подгружает навигации.
            var parent = comment.Parent;
            Set.Remove(comment);
            if (parent is { DeletedAt: not null }
                && !await Set.AnyAsync(c => c.ParentId == parent.Id && c.Id != commentId, cancellationToken))
                Set.Remove(parent);
        }

        await Context.SaveChangesAsync(cancellationToken);
    }

    // Сначала Id страницы в нужном порядке, потом комментарии с ответами: порядок задаёт только база, и сортировать
    // заново в памяти не нужно (Guid там сравнивается не так, как в SQL Server).
    public async Task<IReadOnlyList<CommentThread>> GetThreadsAsync(
        Guid reviewId, Guid? viewerId, int skip = 0, int take = 20, ContentSort sort = ContentSort.Newest,
        CancellationToken cancellationToken = default)
    {
        await EnsurePublishedAsync(reviewId, cancellationToken);

        var ids = await Sorted(TopLevel(reviewId), sort)
            .Skip(Math.Max(skip, 0))
            .Take(Math.Clamp(take, 1, MaxPageSize))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var comments = await Details(
                Set.Where(c => ids.Contains(c.Id) || (c.ParentId != null && ids.Contains(c.ParentId.Value)))
                    .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
                viewerId)
            .ToListAsync(cancellationToken);
        var topLevel = comments.Where(c => c.ParentId is null).ToDictionary(c => c.Id);
        var repliesByParent = comments.Where(c => c.ParentId is not null).ToLookup(c => c.ParentId);

        // Между запросами комментарий могли удалить совсем: такого на странице просто нет.
        return ids
            .Where(topLevel.ContainsKey)
            .Select(id => new CommentThread(topLevel[id], repliesByParent[id].ToList()))
            .ToList();
    }

    public async Task<int> CountThreadsAsync(Guid reviewId, CancellationToken cancellationToken = default) =>
        await TopLevel(reviewId).CountAsync(cancellationToken);

    public async Task<CommentVotes> SetVoteAsync(Guid userId, Guid commentId, VoteType? vote, CancellationToken cancellationToken = default)
    {
        var comment = await Set
            .Where(c => c.Id == commentId && c.DeletedAt == null && c.Review.Status == ReviewStatus.Published)
            .Select(c => new { c.UserId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Comment not found.");
        if (comment.UserId == userId)
            throw new ValidationException("You cannot vote for your own comment.");

        var votes = Context.ReviewCommentVotes;
        var existing = await votes.FirstOrDefaultAsync(v => v.CommentId == commentId && v.UserId == userId, cancellationToken);

        if (vote is not { } type)
        {
            if (existing is not null)
                votes.Remove(existing);
        }
        else if (existing is not null)
            existing.Type = type;
        else
            votes.Add(new ReviewCommentVote { CommentId = commentId, UserId = userId, Type = type });

        await Context.SaveChangesAsync(cancellationToken);

        return new CommentVotes(
            commentId,
            await votes.CountAsync(v => v.CommentId == commentId && v.Type == VoteType.Like, cancellationToken),
            await votes.CountAsync(v => v.CommentId == commentId && v.Type == VoteType.Dislike, cancellationToken),
            vote);
    }

    private IQueryable<ReviewComment> TopLevel(Guid reviewId) =>
        Set.Where(c => c.ReviewId == reviewId && c.ParentId == null);

    // Порядок комментариев верхнего уровня; у удалённого с ответами лайков нет. Id в конце — чтобы страницы не повторяли
    // и не теряли комментарии.
    private static IOrderedQueryable<ReviewComment> Sorted(IQueryable<ReviewComment> comments, ContentSort sort) =>
        sort switch
        {
            ContentSort.Oldest => comments.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            ContentSort.Likes => comments
                .OrderByDescending(c => c.Votes.Count(v => v.Type == VoteType.Like))
                .ThenByDescending(c => c.CreatedAt).ThenBy(c => c.Id),
            _ => comments.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
        };

    // Автор и голоса — сразу проекцией: ленивая загрузка делала бы по запросу на каждый комментарий.
    private static IQueryable<CommentDetails> Details(IQueryable<ReviewComment> comments, Guid? viewerId) =>
        comments.Select(ToDetails(viewerId));

    private static Expression<Func<ReviewComment, CommentDetails>> ToDetails(Guid? viewerId) =>
        c => new CommentDetails(
            c.Id,
            c.ReviewId,
            c.ParentId,
            c.UserId,
            c.User == null ? null : c.User.Reviewer != null ? c.User.Reviewer.FullName : c.User.Name,
            c.User == null || c.User.Reviewer == null ? null : (Guid?)c.User.Reviewer.Id,
            c.User == null ? null : c.User.AvatarUpdatedAt,
            c.Text,
            c.CreatedAt,
            c.DeletedAt != null,
            c.Votes.Count(v => v.Type == VoteType.Like),
            c.Votes.Count(v => v.Type == VoteType.Dislike),
            c.Votes.Where(v => v.UserId == viewerId).Select(v => (VoteType?)v.Type).FirstOrDefault());

    private async Task EnsurePublishedAsync(Guid reviewId, CancellationToken cancellationToken)
    {
        if (!await Context.Reviews.AnyAsync(r => r.Id == reviewId && r.Status == ReviewStatus.Published, cancellationToken))
            throw new KeyNotFoundException("Review not found.");
    }

    private async Task EnsureCanReplyAsync(Guid parentId, Guid reviewId, CancellationToken cancellationToken)
    {
        var parent = await Set
            .Where(c => c.Id == parentId && c.ReviewId == reviewId)
            .Select(c => new { c.ParentId, c.DeletedAt })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Comment not found.");

        if (parent.ParentId is not null)
            throw new ValidationException("Replies can only be added to a top-level comment.");
        if (parent.DeletedAt is not null)
            throw new ValidationException("This comment has been deleted.");
    }
}
