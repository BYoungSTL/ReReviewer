using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ReReviewer.IntegrationTests.Infrastructure;

namespace ReReviewer.IntegrationTests.Api;

// Новости через API: персонал публикует их формой multipart/form-data вместе с обложкой, читать может кто угодно.
// Кто может публиковать, проверяет AccessRulesTests.
[Collection(ApiCollection.Name)]
public class NewsApiTests(ApiFixture api)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 7, 7, 7];

    [Fact]
    public async Task Staff_PublishesEditsAndDeletes_EveryoneReads()
    {
        using var moderator = api.CreateClient(ApiFixture.Moderator);
        using var anonymous = api.CreateClient(ApiFixture.Anonymous);

        using var created = await moderator.PostAsync("api/news", Form(("title", "Новость"), ("text", "Абзац 1\r\n\r\nАбзац 2"),
            ("titleEn", "News"), ("textEn", "Paragraph")).WithCover(Png, "cover.png"));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        created.Headers.Location!.ToString().ShouldEndWith($"api/News/{id}", Case.Insensitive);

        var article = await anonymous.GetFromJsonAsync<JsonElement>($"api/news/{id}");
        (article.GetProperty("title").GetString(), article.GetProperty("text").GetString(), article.GetProperty("titleEn").GetString())
            .ShouldBe(("Новость", "Абзац 1\n\nАбзац 2", "News"));
        article.GetProperty("createdAt").GetString().ShouldEndWith("Z");
        article.GetProperty("coverUpdatedAt").ValueKind.ShouldBe(JsonValueKind.String);
        var list = await anonymous.GetFromJsonAsync<JsonElement>("api/news?pageSize=1");
        list.GetProperty("items")[0].GetProperty("id").GetString().ShouldBe(id);

        using (var cover = await anonymous.GetAsync($"api/news/{id}/cover"))
        {
            cover.StatusCode.ShouldBe(HttpStatusCode.OK);
            cover.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
            cover.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
            (await cover.Content.ReadAsByteArrayAsync()).ShouldBe(Png);
        }

        using var edited = await moderator.PutAsync($"api/news/{id}", Form(("title", "Исправлено"), ("text", "Текст"), ("removeCover", "true")));
        edited.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = await edited.Content.ReadFromJsonAsync<JsonElement>();
        saved.GetProperty("title").GetString().ShouldBe("Исправлено");
        saved.GetProperty("titleEn").ValueKind.ShouldBe(JsonValueKind.Null);
        saved.GetProperty("coverUpdatedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        saved.GetProperty("updatedAt").ValueKind.ShouldBe(JsonValueKind.String);
        (await anonymous.GetAsync($"api/news/{id}/cover")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await moderator.DeleteAsync($"api/news/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await anonymous.GetAsync($"api/news/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task InvalidForm_Returns400_AndSavesNothing()
    {
        using var admin = api.CreateClient(ApiFixture.Admin);
        var before = (await admin.GetFromJsonAsync<JsonElement>("api/news")).GetProperty("totalCount").GetInt32();

        (await DetailAsync(await admin.PostAsync("api/news", Form(("title", "Без текста")))))
            .ShouldBe("News text must not be empty.");
        (await DetailAsync(await admin.PostAsync("api/news", Form(("title", "Новость"), ("text", "Текст")).WithCover("GIF89a"u8.ToArray(), "cover.gif"))))
            .ShouldBe("Cover must be a PNG, JPEG or WebP image.");
        (await DetailAsync(await admin.PutAsync($"api/news/{Guid.NewGuid()}", Form(("title", "Новость"), ("text", "Текст"))), HttpStatusCode.NotFound))
            .ShouldBe("NewsArticle not found.");

        (await admin.GetFromJsonAsync<JsonElement>("api/news")).GetProperty("totalCount").GetInt32().ShouldBe(before);
    }

    private static MultipartFormDataContent Form(params (string Name, string Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
            form.Add(new StringContent(value), name);

        return form;
    }

    private static async Task<string?> DetailAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.BadRequest)
    {
        using (response)
        {
            response.StatusCode.ShouldBe(expected);

            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
        }
    }
}

internal static class NewsFormExtensions
{
    public static MultipartFormDataContent WithCover(this MultipartFormDataContent form, byte[] content, string fileName)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "cover", fileName);

        return form;
    }
}
