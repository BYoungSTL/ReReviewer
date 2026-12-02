using Microsoft.EntityFrameworkCore;
using ReReviewer.Data.CRUD.Base;
using ReReviewer.Data.Entities;
using ReReviewer.Data.Interfaces;

namespace ReReviewer.Data.CRUD;

public class UserService(ReReviewerDbContext context) : BaseService<User, Guid>(context), IUserService
{
    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        await Set.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    // iat в токене — с точностью до секунды и округлён вниз, поэтому токен, выданный в ту же секунду сразу
    // после смены пароля, иначе тоже был бы отклонён.
    public async Task<bool> AcceptsTokenAsync(Guid userId, DateTime issuedAt, CancellationToken cancellationToken = default)
    {
        var issuedBefore = issuedAt.AddSeconds(1);

        return await Set.AnyAsync(
            u => u.Id == userId && u.BlockedAt == null && (u.PasswordChangedAt == null || u.PasswordChangedAt < issuedBefore),
            cancellationToken);
    }

    public async Task<UserAvatar?> GetAvatarAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await Context.UserAvatars.AsNoTracking().FirstOrDefaultAsync(a => a.Id == userId, cancellationToken);

    public async Task<User> SetAvatarAsync(Guid userId, byte[] content, string contentType, CancellationToken cancellationToken = default)
    {
        var user = await GetRequiredAsync(userId, cancellationToken);
        var avatar = await Context.UserAvatars.FindAsync([userId], cancellationToken);
        var now = DateTime.UtcNow;

        if (avatar is null)
            Context.UserAvatars.Add(new UserAvatar { Id = userId, Content = content, ContentType = contentType, UpdatedAt = now });
        else
        {
            avatar.Content = content;
            avatar.ContentType = contentType;
            avatar.UpdatedAt = now;
        }

        user.AvatarUpdatedAt = now;
        await RemoveAvatarReportsAsync(userId, cancellationToken);
        await Context.SaveChangesAsync(cancellationToken);

        return user;
    }

    // Голоса, комментарии и жалобы пользователя каскадом не удаляются (см. ReReviewerDbContext), поэтому убираются здесь,
    // одной транзакцией с аккаунтом. Чужие ответы остаются: комментарий с ними становится удалённым, без автора и текста.
    public override async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);

        // Жалобы самого пользователя и жалобы на его отзывы, комментарии и аватарку.
        await Context.Reports
            .Where(r => r.ReporterId == id || r.AvatarUserId == id || r.Review!.UserId == id || r.Comment!.UserId == id)
            .ExecuteDeleteAsync(cancellationToken);

        await Context.ReviewVotes.Where(v => v.UserId == id).ExecuteDeleteAsync(cancellationToken);
        await Context.ReviewCommentVotes.Where(v => v.UserId == id).ExecuteDeleteAsync(cancellationToken);

        // Сначала ответы: после них видно, на каких комментариях пользователя держатся ответы других людей.
        var comments = Context.ReviewComments.Where(c => c.UserId == id);
        await comments.Where(c => c.ParentId != null).ExecuteDeleteAsync(cancellationToken);
        await comments.Where(c => !c.Replies.Any()).ExecuteDeleteAsync(cancellationToken);
        await Context.ReviewCommentVotes.Where(v => v.Comment.UserId == id).ExecuteDeleteAsync(cancellationToken);
        await comments.ExecuteUpdateAsync(
            c => c
                .SetProperty(x => x.DeletedAt, DateTime.UtcNow)
                .SetProperty(x => x.Text, string.Empty)
                .SetProperty(x => x.UserId, (Guid?)null),
            cancellationToken);
        // Места удалённых раньше комментариев, на которых держались только его ответы.
        await Context.ReviewComments.Where(c => c.DeletedAt != null && !c.Replies.Any()).ExecuteDeleteAsync(cancellationToken);

        var deleted = await base.DeleteAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return deleted;
    }

    public async Task<User> RemoveAvatarAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await GetRequiredAsync(userId, cancellationToken);
        var avatar = await Context.UserAvatars.FindAsync([userId], cancellationToken);

        if (avatar is not null)
            Context.UserAvatars.Remove(avatar);

        user.AvatarUpdatedAt = null;
        await RemoveAvatarReportsAsync(userId, cancellationToken);
        await Context.SaveChangesAsync(cancellationToken);

        return user;
    }

    // Жаловались на прежнюю картинку: с её заменой или удалением жалобы снимаются.
    private async Task RemoveAvatarReportsAsync(Guid userId, CancellationToken cancellationToken) =>
        Context.Reports.RemoveRange(await Context.Reports.Where(r => r.AvatarUserId == userId).ToListAsync(cancellationToken));
}
