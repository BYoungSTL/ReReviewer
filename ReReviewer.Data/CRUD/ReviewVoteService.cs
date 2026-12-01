using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD.Base;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Entities.Enums;
using ReReviewer.Data.Interfaces;
using ReReviewer.Data.Models;

namespace ReReviewer.Data.CRUD;

// Голосуют только за опубликованные отзывы: остальные на сайте не видны, и для голосования их как будто нет.
public class ReviewVoteService(ReReviewerDbContext context)
    : BaseService<ReviewVote, Guid>(context), IReviewVoteService
{
    public async Task SetVoteAsync(Guid userId, Guid reviewId, VoteType? vote, CancellationToken cancellationToken = default)
    {
        var review = await Context.Reviews
            .Where(r => r.Id == reviewId && r.Status == ReviewStatus.Published)
            .Select(r => new { r.UserId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Review not found.");
        if (review.UserId == userId)
            throw new ValidationException("You cannot vote for your own review.");

        var existing = await Set.FirstOrDefaultAsync(v => v.ReviewId == reviewId && v.UserId == userId, cancellationToken);

        if (vote is not { } type)
        {
            if (existing is not null)
                Set.Remove(existing);
        }
        else if (existing is not null)
            existing.Type = type;
        else
            Set.Add(new ReviewVote { ReviewId = reviewId, UserId = userId, Type = type });

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReviewReactions>> GetReactionsAsync(
        IReadOnlyCollection<Guid> reviewIds, Guid? viewerId, CancellationToken cancellationToken = default) =>
        await Context.Reviews
            .Where(r => reviewIds.Contains(r.Id) && r.Status == ReviewStatus.Published)
            .Select(r => new ReviewReactions(
                r.Id,
                r.Votes.Count(v => v.Type == VoteType.Like),
                r.Votes.Count(v => v.Type == VoteType.Dislike),
                r.Comments.Count(c => c.DeletedAt == null),
                r.Votes.Where(v => v.UserId == viewerId).Select(v => (VoteType?)v.Type).FirstOrDefault()))
            .ToListAsync(cancellationToken);
}
