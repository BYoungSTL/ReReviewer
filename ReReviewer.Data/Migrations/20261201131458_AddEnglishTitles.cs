using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReReviewer.Data.Migrations
{
    // Названия знаков и критериев на английском. У заведённых раньше известных записей перевод проставляется здесь,
    // у остальных остаётся NULL: на английском сайте они видны под русским названием.
    /// <inheritdoc />
    public partial class AddEnglishTitles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TitleEn",
                table: "Criteria",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleEn",
                table: "Badges",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE b SET TitleEn = v.TitleEn
                FROM Badges b
                JOIN (VALUES (N'Объективный',       N'Unbiased'),
                             (N'Глубокий разбор',   N'In-depth analysis'),
                             (N'Без спойлеров',     N'Spoiler-free'),
                             (N'Ветеран индустрии', N'Industry veteran')) AS v(Title, TitleEn) ON v.Title = b.Title;
                """);

            migrationBuilder.Sql("""
                UPDATE c SET TitleEn = v.TitleEn
                FROM Criteria c
                JOIN (VALUES (N'Объективность',   N'Objectivity'),
                             (N'Глубина анализа', N'Depth of analysis'),
                             (N'Подача',          N'Presentation'),
                             (N'Знание игры',     N'Game knowledge')) AS v(Title, TitleEn) ON v.Title = c.Title;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TitleEn",
                table: "Criteria");

            migrationBuilder.DropColumn(
                name: "TitleEn",
                table: "Badges");
        }
    }
}
