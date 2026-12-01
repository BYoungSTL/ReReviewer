using ReReviewer.Application.ViewModels;

namespace ReReviewer.Application.Interfaces;

public interface IReviewVoteAppService
{
    // Возвращает голоса отзыва после изменения.
    public Task<ReviewReactionsViewModel> VoteAsync(Guid userId, Guid reviewId, VoteViewModel vote);
    public Task<ReviewReactionsViewModel> ClearVoteAsync(Guid userId, Guid reviewId);

    // viewerId = null — гость. Неопубликованных и несуществующих отзывов в ответе нет.
    public Task<List<ReviewReactionsViewModel>> GetReactionsAsync(IReadOnlyCollection<Guid> reviewIds, Guid? viewerId);
}
