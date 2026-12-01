using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Api;

// Жалобы через API: читатель жалуется, модератор принимает или отклоняет.
[Collection(ApiCollection.Name)]
public class ReportsApiTests(ApiFixture api)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8];

    [Fact]
    public async Task ApprovedReport_UnpublishesReview()
    {
        var (reviewId, reviewerId, author, _) = await PublishedReviewAsync();
        var (first, _) = await ReaderAsync();
        var (second, _) = await ReaderAsync();
        await ReportAsync(first, "Review", reviewId, "Spam");
        await ReportAsync(second, "Review", reviewId, "Other", "  Реклама магазина  ");

        using var moderator = api.CreateClient(ApiFixture.Moderator);
        var item = (await FindAsync(moderator, reviewId)).ShouldNotBeNull();
        (item.GetProperty("target").GetString(), item.GetProperty("reviewerId").GetString(), item.GetProperty("text").GetString())
            .ShouldBe(("Review", reviewerId, "Отзыв"));
        item.GetProperty("reports").EnumerateArray().Select(r => r.GetProperty("text").GetString()).ShouldBe([null, "Реклама магазина"]);
        (await moderator.PostAsync($"api/reports/{IdOf(item)}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var anonymous = api.CreateClient(ApiFixture.Anonymous);
        (await anonymous.GetAsync($"api/reviews/{reviewId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await author.GetFromJsonAsync<JsonElement>($"api/reviews/{reviewId}")).GetProperty("status").GetString().ShouldBe("Rejected");
        (await FindAsync(moderator, reviewId)).ShouldBeNull();
        using var again = await moderator.PostAsync($"api/reports/{IdOf(item)}/approve", null);
        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString().ShouldBe("Report not found.");
    }

    [Fact]
    public async Task ApprovedReport_DeletesComment()
    {
        var (reviewId, _, _, _) = await PublishedReviewAsync();
        var (commenter, _) = await ReaderAsync();
        var (reader, _) = await ReaderAsync();
        using var created = await commenter.PostAsJsonAsync("api/comments", new { reviewId, text = "Грубость" });
        var commentId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        await ReportAsync(reader, "Comment", commentId, "Abuse");

        using var moderator = api.CreateClient(ApiFixture.Moderator);
        var item = (await FindAsync(moderator, commentId)).ShouldNotBeNull();
        (await moderator.PostAsync($"api/reports/{IdOf(item)}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await reader.GetFromJsonAsync<JsonElement>($"api/comments?reviewId={reviewId}")).GetProperty("items").GetArrayLength().ShouldBe(0);
        (await FindAsync(moderator, commentId)).ShouldBeNull();
    }

    [Fact]
    public async Task ApprovedReport_RemovesAvatar()
    {
        var (owner, ownerId) = await ReaderAsync();
        var (reader, _) = await ReaderAsync();
        (await DetailAsync(await PostReportAsync(reader, "Avatar", ownerId, "Inappropriate"), HttpStatusCode.NotFound)).ShouldBe("Avatar not found.");
        await SetAvatarAsync(owner);
        await ReportAsync(reader, "Avatar", ownerId, "Inappropriate");

        using var moderator = api.CreateClient(ApiFixture.Moderator);
        var item = (await FindAsync(moderator, ownerId)).ShouldNotBeNull();
        item.GetProperty("authorAvatarUpdatedAt").GetString().ShouldEndWith("Z");
        (await moderator.PostAsync($"api/reports/{IdOf(item)}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var anonymous = api.CreateClient(ApiFixture.Anonymous);
        (await anonymous.GetAsync($"api/users/{ownerId}/avatar")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.GetFromJsonAsync<JsonElement>("api/auth/me")).GetProperty("avatarUpdatedAt").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    // Модератор смотрит на страницу с прежней аватаркой, а её уже заменили: решение по ней новую картинку не трогает.
    [Fact]
    public async Task DecisionOnReplacedAvatar_DoesNotTouchNewOne()
    {
        var (owner, ownerId) = await ReaderAsync();
        var (reader, _) = await ReaderAsync();
        await SetAvatarAsync(owner);
        await ReportAsync(reader, "Avatar", ownerId, "Abuse");
        using var moderator = api.CreateClient(ApiFixture.Moderator);
        var item = (await FindAsync(moderator, ownerId)).ShouldNotBeNull();
        await SetAvatarAsync(owner);
        await ReportAsync(reader, "Avatar", ownerId, "Abuse");

        (await moderator.PostAsync($"api/reports/{IdOf(item)}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var anonymous = api.CreateClient(ApiFixture.Anonymous);
        (await anonymous.GetAsync($"api/users/{ownerId}/avatar")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RejectedReport_LeavesContent_AndCannotBeRepeated()
    {
        var (reviewId, _, author, _) = await PublishedReviewAsync();
        var (reader, _) = await ReaderAsync();
        await ReportAsync(reader, "Review", reviewId, "Spam");
        (await DetailAsync(await PostReportAsync(reader, "Review", reviewId, "Abuse"), HttpStatusCode.BadRequest)).ShouldBe("You have already reported this.");
        (await DetailAsync(await PostReportAsync(author, "Review", reviewId, "Spam"), HttpStatusCode.BadRequest)).ShouldBe("You cannot report your own content.");
        (await DetailAsync(await PostReportAsync(reader, "Review", reviewId, "Other"), HttpStatusCode.BadRequest)).ShouldBe("Describe the violation.");

        using var moderator = api.CreateClient(ApiFixture.Moderator);
        var item = (await FindAsync(moderator, reviewId)).ShouldNotBeNull();
        (await moderator.PostAsync($"api/reports/{IdOf(item)}/reject", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var anonymous = api.CreateClient(ApiFixture.Anonymous);
        (await anonymous.GetAsync($"api/reviews/{reviewId}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await FindAsync(moderator, reviewId)).ShouldBeNull();
        (await DetailAsync(await PostReportAsync(reader, "Review", reviewId, "Spam"), HttpStatusCode.BadRequest)).ShouldBe("You have already reported this.");
    }

    // Кто пожаловался, знают только модераторы: ни автору, ни гостю API этого нигде не отдаёт.
    [Fact]
    public async Task Queue_IsClosedForReaders()
    {
        var (reader, _) = await ReaderAsync();

        (await reader.GetAsync("api/reports/moderation")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeletingUser_WithReportsOnBothSides_Succeeds()
    {
        var (reviewId, _, _, authorId) = await PublishedReviewAsync();
        var (reader, readerId) = await ReaderAsync();
        await SetAvatarAsync(reader);
        await ReportAsync(reader, "Review", reviewId, "Spam");
        var (other, _) = await ReaderAsync();
        await ReportAsync(other, "Avatar", readerId, "Abuse");
        using var admin = api.CreateClient(ApiFixture.Admin);

        (await admin.DeleteAsync($"api/users/{readerId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.DeleteAsync($"api/users/{authorId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await FindAsync(admin, reviewId)).ShouldBeNull();
        (await FindAsync(admin, readerId)).ShouldBeNull();
    }

    private static string IdOf(JsonElement item) =>
        item.GetProperty("id").GetString()!;

    private static async Task<HttpResponseMessage> PostReportAsync(HttpClient client, string target, string targetId, string reason, string? text = null) =>
        await client.PostAsJsonAsync("api/reports", new { target, targetId, reason, text });

    private static async Task ReportAsync(HttpClient client, string target, string targetId, string reason, string? text = null)
    {
        using var response = await PostReportAsync(client, target, targetId, reason, text);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<JsonElement?> FindAsync(HttpClient staff, string targetId)
    {
        var queue = await staff.GetFromJsonAsync<JsonElement>("api/reports/moderation?pageSize=100");
        var found = queue.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("targetId").GetString() == targetId).ToList();

        return found.Count == 0 ? null : found.Single();
    }

    private static async Task<string?> DetailAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            response.StatusCode.ShouldBe(expected);

            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
        }
    }

    private static async Task SetAvatarAsync(HttpClient client)
    {
        var content = new ByteArrayContent(Png);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { content, "file", "avatar.png" } };
        using var response = await client.PutAsync("api/users/me/avatar", form);
        response.EnsureSuccessStatusCode();
    }

    private async Task<(string ReviewId, string ReviewerId, HttpClient Author, string AuthorId)> PublishedReviewAsync()
    {
        using var admin = api.CreateClient(ApiFixture.Admin);
        using var genre = await admin.PostAsJsonAsync("api/genres", new { title = TestData.Unique("Genre") });
        var genreId = (await genre.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        using var reviewer = await admin.PostAsJsonAsync("api/reviewers", new { fullName = TestData.Unique("Reviewer"), genres = new[] { new { id = genreId } } });
        var reviewerId = (await reviewer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        var (author, authorId) = await ReaderAsync();
        using var review = await author.PostAsJsonAsync("api/reviews", new { reviewerId, text = "Отзыв", score = 7 });
        var reviewId = (await review.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        (await admin.PostAsync($"api/reviews/{reviewId}/approve", null)).EnsureSuccessStatusCode();

        return (reviewId, reviewerId, author, authorId);
    }

    private async Task<(HttpClient Client, string Id)> ReaderAsync()
    {
        var client = api.Factory.CreateClient();
        var email = $"{Guid.NewGuid():N}@test.local";
        (await client.PostAsJsonAsync("api/auth/register", new { name = "reader", email, password = ApiFixture.Password })).EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await ApiFixture.LoginAsync(client, email));

        return (client, (await client.GetFromJsonAsync<JsonElement>("api/auth/me")).GetProperty("id").GetString()!);
    }
}
