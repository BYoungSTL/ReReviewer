using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReReviewer.Application.Interfaces;
using ReReviewer.Application.ViewModels;
using ReReviewer.Controllers.Base;

namespace ReReviewer.Controllers;

// Комментарии к опубликованным отзывам. Читать может кто угодно, писать и голосовать — вошедший (автор — всегда из токена).
// Комментарий виден сразу; автор может удалить свой, модератор и администратор — любой.
[Authorize]
public class CommentsController(IReviewCommentAppService commentAppService) : BaseController
{
    // Комментарии верхнего уровня, каждый со всеми ответами. sort: newest (по умолчанию), oldest или likes.
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<PagedViewModel<ReviewCommentViewModel>>> GetByReview(
        Guid reviewId, int page = 1, int pageSize = 20, string? sort = null) =>
        await commentAppService.GetCommentsAsync(reviewId, CurrentUserIdOrNull, IsStaff, page, pageSize, sort);

    [HttpPost]
    [ProducesResponseType<ReviewCommentViewModel>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ReviewCommentViewModel>> Create(NewCommentViewModel comment) =>
        StatusCode(StatusCodes.Status201Created, await commentAppService.AddCommentAsync(CurrentUserId, comment));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await commentAppService.DeleteCommentAsync(id, CurrentUserId, IsStaff);

        return NoContent();
    }

    // Поставить или сменить голос.
    [HttpPut("{id:guid}/vote")]
    public async Task<ActionResult<CommentVotesViewModel>> Vote(Guid id, VoteViewModel vote) =>
        await commentAppService.VoteAsync(CurrentUserId, id, vote);

    [HttpDelete("{id:guid}/vote")]
    public async Task<ActionResult<CommentVotesViewModel>> ClearVote(Guid id) =>
        await commentAppService.ClearVoteAsync(CurrentUserId, id);
}
