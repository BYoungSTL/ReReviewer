using System.ComponentModel.DataAnnotations;
using ReReviewer.Application.Services.Base;
using ReReviewer.Application.ViewModels;
using ReReviewer.Data.Models;

namespace ReReviewer.UnitTests.Services;

public class InputValidationTests
{
    [Fact]
    public void RequiredText_TrimsValue() =>
        InputValidation.RequiredText("  RPG  ", "Genre title").ShouldBe("RPG");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RequiredText_Empty_ThrowsWithFieldName(string? value) =>
        Should.Throw<ValidationException>(() => InputValidation.RequiredText(value, "Genre title"))
            .Message.ShouldBe("Genre title must not be empty.");

    [Theory]
    [InlineData("  text  ", "text")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void OptionalText_TrimsOrReturnsNull(string? value, string? expected) =>
        InputValidation.OptionalText(value).ShouldBe(expected);

    [Theory]
    [InlineData(" abc ", "abc")]
    [InlineData("  ", null)]
    public void OptionalText_WithMaxLength_TrimsOrReturnsNull(string? value, string? expected) =>
        InputValidation.OptionalText(value, 3, "Title").ShouldBe(expected);

    [Fact]
    public void OptionalText_TooLong_Throws() =>
        Should.Throw<ValidationException>(() => InputValidation.OptionalText("abcd", 3, "Title"))
            .Message.ShouldBe("Title must be at most 3 characters long.");

    [Theory]
    [InlineData(null, ContentSort.Newest)]
    [InlineData("", ContentSort.Newest)]
    [InlineData("newest", ContentSort.Newest)]
    [InlineData("OLDEST", ContentSort.Oldest)]
    [InlineData("likes", ContentSort.Likes)]
    public void ParseSort_ByNameIgnoringCase_DefaultsToNewest(string? sort, ContentSort expected) =>
        InputValidation.ParseSort(sort).ShouldBe(expected);

    // Число Enum.TryParse принял бы, а адрес с ним — опечатка.
    [Theory]
    [InlineData("popular")]
    [InlineData("2")]
    [InlineData(" likes")]
    public void ParseSort_Unknown_Throws(string sort) =>
        Should.Throw<ValidationException>(() => InputValidation.ParseSort(sort))
            .Message.ShouldBe($"Unknown sort order '{sort}'. Allowed: Newest, Oldest, Likes.");

    [Fact]
    public void RequiredIds_ReturnsIdsInOrder()
    {
        GenreViewModel[] genres = [new() { Id = 3 }, new() { Id = 1 }];

        InputValidation.RequiredIds(genres, g => g.Id, "Genre").ShouldBe([3, 1]);
    }

    [Fact]
    public void RequiredIds_ItemWithoutId_Throws()
    {
        GenreViewModel[] genres = [new() { Id = 3 }, new() { Title = "RPG" }];

        Should.Throw<ValidationException>(() => InputValidation.RequiredIds(genres, g => g.Id, "Genre"))
            .Message.ShouldBe("Genre id is required.");
    }
}