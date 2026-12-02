using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Api;

// Обсуждение опубликованного отзыва через API: голоса, комментарии, ответы, права на удаление.
[Collection(ApiCollection.Name)]
public class DiscussionApiTests(ApiFixture api)
{
    [Fact]
    public async Task Votes_AreCounted_ChangedAndCleared()
    {
        var (reviewId, author) = await PublishedReviewAsync();
        var (reader, _) = await ReaderAsync();
        using var anonymous = api.CreateClient(ApiFixture.Anonymous);

        (await VoteAsync(reader, $"api/reviews/{reviewId}/vote", "like")).GetProperty("myVote").GetString().ShouldBe("Like");
        var seenByGuest = await ReactionsAsync(anonymous, reviewId);
        (seenByGuest.GetProperty("likeCount").GetInt32(), seenByGuest.GetProperty("dislikeCount").GetInt32()).ShouldBe((1, 0));
        seenByGuest.GetProperty("myVote").ValueKind.ShouldBe(JsonValueKind.Null);

        (await VoteAsync(reader, $"api/reviews/{reviewId}/vote", "Dislike")).GetProperty("dislikeCount").GetInt32().ShouldBe(1);
        (await ReactionsAsync(reader, reviewId)).GetProperty("myVote").GetString().ShouldBe("Dislike");

        using var cleared = await reader.DeleteAsync($"api/reviews/{reviewId}/vote");
        (await cleared.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dislikeCount").GetInt32().ShouldBe(0);

        (await DetailAsync(await author.PutAsJsonAsync($"api/reviews/{reviewId}/vote", new { vote = "Like" }), HttpStatusCode.BadRequest))
            .ShouldBe("You cannot vote for your own review.");
        (await DetailAsync(await reader.PutAsJsonAsync($"api/reviews/{reviewId}/vote", new { vote = "0" }), HttpStatusCode.BadRequest))
            .ShouldBe("Unknown vote '0'. Allowed: Like, Dislike.");
    }

    [Fact]
    public async Task Reactions_SkipUnpublishedReviews()
    {
        var (published, author) = await PublishedReviewAsync();
        var pending = await PostReviewAsync(author, await ReviewerAsync());
        using var anonymous = api.CreateClient(ApiFixture.Anonymous);

        var reactions = await anonymous.GetFromJsonAsync<JsonElement>($"api/reviews/reactions?reviewIds={published}&reviewIds={pending}");

        reactions.EnumerateArray().Single().GetProperty("reviewId").GetString().ShouldBe(published);
        (await author.PostAsJsonAsync("api/comments", new { reviewId = pending, text = "Рано" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await anonymous.GetAsync($"api/comments?reviewId={pending}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Comments_AppearImmediately_WithReplies_AndRights()
    {
        var (reviewId, _) = await PublishedReviewAsync();
        var (first, firstId) = await ReaderAsync();
        var (second, _) = await ReaderAsync();
        using var anonymous = api.CreateClient(ApiFixture.Anonymous);
        using var moderator = api.CreateClient(ApiFixture.Moderator);

        var comment = await CommentAsync(first, reviewId, "  Хороший отзыв  ");
        comment.GetProperty("text").GetString().ShouldBe("Хороший отзыв");
        comment.GetProperty("userId").GetString().ShouldBe(firstId);
        comment.GetProperty("createdAt").GetString().ShouldEndWith("Z");
        var commentId = comment.GetProperty("id").GetString()!;
        var reply = await CommentAsync(second, reviewId, "Согласен", commentId);
        (await VoteAsync(second, $"api/comments/{commentId}/vote", "Like")).GetProperty("likeCount").GetInt32().ShouldBe(1);

        var seenByGuest = await ThreadAsync(anonymous, reviewId);
        seenByGuest.GetProperty("canDelete").GetBoolean().ShouldBeFalse();
        seenByGuest.GetProperty("likeCount").GetInt32().ShouldBe(1);
        seenByGuest.GetProperty("replies").EnumerateArray().Single().GetProperty("text").GetString().ShouldBe("Согласен");
        (await ThreadAsync(first, reviewId)).GetProperty("canDelete").GetBoolean().ShouldBeTrue();
        var seenBySecond = await ThreadAsync(second, reviewId);
        seenBySecond.GetProperty("canDelete").GetBoolean().ShouldBeFalse();
        seenBySecond.GetProperty("myVote").GetString().ShouldBe("Like");
        seenBySecond.GetProperty("replies")[0].GetProperty("canDelete").GetBoolean().ShouldBeTrue();
        (await ThreadAsync(moderator, reviewId)).GetProperty("canDelete").GetBoolean().ShouldBeTrue();
        (await ReactionsAsync(anonymous, reviewId)).GetProperty("commentCount").GetInt32().ShouldBe(2);

        (await second.DeleteAsync($"api/comments/{commentId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await first.DeleteAsync($"api/comments/{commentId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var deleted = await ThreadAsync(moderator, reviewId);
        (deleted.GetProperty("isDeleted").GetBoolean(), deleted.GetProperty("canDelete").GetBoolean(), deleted.GetProperty("text").GetString())
            .ShouldBe((true, false, string.Empty));
        deleted.GetProperty("userId").ValueKind.ShouldBe(JsonValueKind.Null);
        (await ReactionsAsync(anonymous, reviewId)).GetProperty("commentCount").GetInt32().ShouldBe(1);

        (await moderator.DeleteAsync($"api/comments/{reply.GetProperty("id").GetString()}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PageAsync(anonymous, reviewId)).GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Comment_InvalidText_Returns400()
    {
        var (reviewId, _) = await PublishedReviewAsync();
        var (reader, _) = await ReaderAsync();

        (await DetailAsync(await reader.PostAsJsonAsync("api/comments", new { reviewId, text = "   " }), HttpStatusCode.BadRequest))
            .ShouldBe("Comment text must not be empty.");
        (await DetailAsync(await reader.PostAsJsonAsync("api/comments", new { reviewId, text = new string('x', 2001) }), HttpStatusCode.BadRequest))
            .ShouldBe("Comment text must be at most 2000 characters long.");
    }

    // Администратор удаляет пользователя через API: его комментарии и голоса не мешают (в базе у них нет каскада).
    [Fact]
    public async Task DeletingUser_WithVotesAndComments_Succeeds()
    {
        var (reviewId, _) = await PublishedReviewAsync();
        var (reader, readerId) = await ReaderAsync();
        var (other, _) = await ReaderAsync();
        var comment = await CommentAsync(reader, reviewId, "Сейчас удалят");
        await CommentAsync(other, reviewId, "Останется", comment.GetProperty("id").GetString());
        await VoteAsync(reader, $"api/reviews/{reviewId}/vote", "Like");
        using var admin = api.CreateClient(ApiFixture.Admin);

        (await admin.DeleteAsync($"api/users/{readerId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var thread = await ThreadAsync(other, reviewId);
        thread.GetProperty("isDeleted").GetBoolean().ShouldBeTrue();
        thread.GetProperty("replies").EnumerateArray().Single().GetProperty("text").GetString().ShouldBe("Останется");
        (await ReactionsAsync(other, reviewId)).GetProperty("likeCount").GetInt32().ShouldBe(0);
    }

    // ?sort= у отзывов обзорщика и пользователя и у комментариев. Лайки считаются без дизлайков.
    [Fact]
    public async Task Lists_SortByDateOrLikes_AndRejectUnknownSort()
    {
        var reviewerId = await ReviewerAsync();
        var (first, firstId) = await ReaderAsync();
        var (second, _) = await ReaderAsync();
        var (third, _) = await ReaderAsync();
        var older = await PostReviewAsync(first, reviewerId);
        var newer = await PostReviewAsync(second, reviewerId);
        await ApproveAsync(older);
        await ApproveAsync(newer);
        await VoteAsync(second, $"api/reviews/{older}/vote", "Like");
        await VoteAsync(third, $"api/reviews/{newer}/vote", "Dislike");
        var liked = (await CommentAsync(first, newer, "Первый")).GetProperty("id").GetString();
        var recent = (await CommentAsync(first, newer, "Второй")).GetProperty("id").GetString();
        await VoteAsync(second, $"api/comments/{liked}/vote", "Like");
        using var anonymous = api.CreateClient(ApiFixture.Anonymous);

        async Task<string?[]> Ids(string url) =>
            (await anonymous.GetFromJsonAsync<JsonElement>(url)).GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("id").GetString()).ToArray();

        (await Ids($"api/reviewers/{reviewerId}/reviews")).ShouldBe([newer, older]);
        (await Ids($"api/reviewers/{reviewerId}/reviews?sort=likes")).ShouldBe([older, newer]);
        (await Ids($"api/reviewers/{reviewerId}/reviews?sort=Oldest&page=2&pageSize=1")).ShouldBe([newer]);
        (await Ids($"api/users/{firstId}/reviews?sort=likes")).ShouldBe([older]);
        (await Ids($"api/comments?reviewId={newer}")).ShouldBe([recent, liked]);
        (await Ids($"api/comments?reviewId={newer}&sort=likes")).ShouldBe([liked, recent]);

        string[] invalid = [$"api/reviewers/{reviewerId}/reviews?sort=best", $"api/users/{firstId}/reviews?sort=best", $"api/comments?reviewId={newer}&sort=best"];
        foreach (var url in invalid)
            (await DetailAsync(await anonymous.GetAsync(url), HttpStatusCode.BadRequest))
                .ShouldBe("Unknown sort order 'best'. Allowed: Newest, Oldest, Likes.");
    }

    private static async Task<JsonElement> VoteAsync(HttpClient client, string url, string vote)
    {
        using var response = await client.PutAsJsonAsync(url, new { vote });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> CommentAsync(HttpClient client, string reviewId, string text, string? parentId = null)
    {
        using var response = await client.PostAsJsonAsync("api/comments", new { reviewId, parentId, text });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> ReactionsAsync(HttpClient client, string reviewId) =>
        (await client.GetFromJsonAsync<JsonElement>($"api/reviews/reactions?reviewIds={reviewId}")).EnumerateArray().Single();

    private static async Task<JsonElement> PageAsync(HttpClient client, string reviewId) =>
        await client.GetFromJsonAsync<JsonElement>($"api/comments?reviewId={reviewId}");

    private static async Task<JsonElement> ThreadAsync(HttpClient client, string reviewId) =>
        (await PageAsync(client, reviewId)).GetProperty("items").EnumerateArray().Single();

    private static async Task<string?> DetailAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            response.StatusCode.ShouldBe(expected);

            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
        }
    }

    private async Task<(string ReviewId, HttpClient Author)> PublishedReviewAsync()
    {
        var (author, _) = await ReaderAsync();
        var reviewId = await PostReviewAsync(author, await ReviewerAsync());
        await ApproveAsync(reviewId);

        return (reviewId, author);
    }

    private async Task ApproveAsync(string reviewId)
    {
        using var moderator = api.CreateClient(ApiFixture.Moderator);
        (await moderator.PostAsync($"api/reviews/{reviewId}/approve", null)).EnsureSuccessStatusCode();
    }

    private static async Task<string> PostReviewAsync(HttpClient author, string reviewerId)
    {
        using var response = await author.PostAsJsonAsync("api/reviews", new { reviewerId, text = "Отзыв", score = 7 });
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }

    private async Task<(HttpClient Client, string Id)> ReaderAsync()
    {
        var client = api.Factory.CreateClient();
        var email = $"{Guid.NewGuid():N}@test.local";
        (await client.PostAsJsonAsync("api/auth/register", new { name = "reader", email, password = ApiFixture.Password })).EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await ApiFixture.LoginAsync(client, email));

        return (client, (await client.GetFromJsonAsync<JsonElement>("api/auth/me")).GetProperty("id").GetString()!);
    }

    private async Task<string> ReviewerAsync()
    {
        using var admin = api.CreateClient(ApiFixture.Admin);
        using var genre = await admin.PostAsJsonAsync("api/genres", new { title = TestData.Unique("Genre") });
        var genreId = (await genre.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        using var reviewer = await admin.PostAsJsonAsync("api/reviewers", new { fullName = TestData.Unique("Reviewer"), genres = new[] { new { id = genreId } } });
        reviewer.EnsureSuccessStatusCode();

        return (await reviewer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }
}
