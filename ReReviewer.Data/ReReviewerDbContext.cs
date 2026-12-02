using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReReviewer.Data.Conversions;
using ReReviewer.Data.Entities;

namespace ReReviewer.Data;

public class ReReviewerDbContext : DbContext
{
    public ReReviewerDbContext(DbContextOptions<ReReviewerDbContext> options) : base(options)
    {

    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Reviewer> Reviewers => Set<Reviewer>();
    public DbSet<Outlet> Outlets => Set<Outlet>();
    public DbSet<ReviewerOutlet> ReviewerOutlets => Set<ReviewerOutlet>();
    public DbSet<Badge> Badges => Set<Badge>();
    public DbSet<ReviewerBadge> ReviewerBadges => Set<ReviewerBadge>();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Criterion> Criteria => Set<Criterion>();
    public DbSet<ReviewCriterionScore> ReviewCriterionScores => Set<ReviewCriterionScore>();
    public DbSet<ReviewerSuggestion> ReviewerSuggestions => Set<ReviewerSuggestion>();
    public DbSet<ReviewerClaim> ReviewerClaims => Set<ReviewerClaim>();
    public DbSet<UserAvatar> UserAvatars => Set<UserAvatar>();
    public DbSet<BadgeNomination> BadgeNominations => Set<BadgeNomination>();
    public DbSet<MaterialSuggestion> MaterialSuggestions => Set<MaterialSuggestion>();
    public DbSet<ReviewVote> ReviewVotes => Set<ReviewVote>();
    public DbSet<ReviewComment> ReviewComments => Set<ReviewComment>();
    public DbSet<ReviewCommentVote> ReviewCommentVotes => Set<ReviewCommentVote>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<NewsArticle> NewsArticles => Set<NewsArticle>();
    public DbSet<NewsCover> NewsCovers => Set<NewsCover>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        UserConfiguration(modelBuilder.Entity<User>());
        RoleConfiguration(modelBuilder.Entity<Role>());
        ReviewerConfiguration(modelBuilder.Entity<Reviewer>());
        OutletConfiguration(modelBuilder.Entity<Outlet>());
        ReviewerOutletConfiguration(modelBuilder.Entity<ReviewerOutlet>());
        BadgeConfiguration(modelBuilder.Entity<Badge>());
        ReviewerBadgeConfiguration(modelBuilder.Entity<ReviewerBadge>());
        GenreConfiguration(modelBuilder.Entity<Genre>());
        GameConfiguration(modelBuilder.Entity<Game>());
        MaterialConfiguration(modelBuilder.Entity<Material>());
        ReviewConfiguration(modelBuilder.Entity<Review>());
        CriterionConfiguration(modelBuilder.Entity<Criterion>());
        ReviewCriterionScoreConfiguration(modelBuilder.Entity<ReviewCriterionScore>());
        ReviewerSuggestionConfiguration(modelBuilder.Entity<ReviewerSuggestion>());
        ReviewerClaimConfiguration(modelBuilder.Entity<ReviewerClaim>());
        UserAvatarConfiguration(modelBuilder.Entity<UserAvatar>());
        BadgeNominationConfiguration(modelBuilder.Entity<BadgeNomination>());
        MaterialSuggestionConfiguration(modelBuilder.Entity<MaterialSuggestion>());
        ReviewVoteConfiguration(modelBuilder.Entity<ReviewVote>());
        ReviewCommentConfiguration(modelBuilder.Entity<ReviewComment>());
        ReviewCommentVoteConfiguration(modelBuilder.Entity<ReviewCommentVote>());
        ReportConfiguration(modelBuilder.Entity<Report>());
        NewsArticleConfiguration(modelBuilder.Entity<NewsArticle>());
        NewsCoverConfiguration(modelBuilder.Entity<NewsCover>());
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {

    }

    // Даты читаются из базы как UTC (см. UtcDateTimeConverter). Тип столбцов не меняется, миграция не нужна.
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    // Каскадом удаляется только то, что принадлежит удаляемой записи:
    // отзывы пользователя, баллы отзыва и связи many-to-many (в том числе ссылки отзыва на материалы).
    // Обзорщика, игру и критерий нельзя удалить, пока на них ссылаются отзывы, материалы
    // или оценки, — чтобы случайно не снести отзывы пользователей.
    #region EntitiesConfigs

    private void UserConfiguration(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Name).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Email).IsRequired().HasMaxLength(250);
        builder.Property(e => e.PasswordHash).IsRequired();
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => e.Email).IsUnique();

        builder
            .HasMany(e => e.Roles)
            .WithMany(e => e.Users)
            .UsingEntity(j => j.ToTable("UserRoles"));

        builder
            .HasMany(e => e.Reviews)
            .WithOne(e => e.User)
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.Reviewer)
            .WithOne(e => e.User)
            .HasForeignKey<Reviewer>(e => e.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }

    private void RoleConfiguration(EntityTypeBuilder<Role> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(100);

        builder.HasIndex(e => e.Title).IsUnique();
    }

    private void ReviewerConfiguration(EntityTypeBuilder<Reviewer> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.About).HasMaxLength(1000);
        // Список адресов хранится JSON-массивом в одной колонке: искать по ним не нужно.
        builder.PrimitiveCollection(e => e.Links).IsRequired();

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.FullName).IsRequired().HasMaxLength(250);

        builder
            .HasMany(e => e.Materials)
            .WithOne(e => e.Reviewer)
            .HasForeignKey(e => e.ReviewerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(e => e.Reviews)
            .WithOne(e => e.Reviewer)
            .HasForeignKey(e => e.ReviewerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(e => e.Outlets)
            .WithOne(e => e.Reviewer)
            .HasForeignKey(e => e.ReviewerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Badges)
            .WithOne(e => e.Reviewer)
            .HasForeignKey(e => e.ReviewerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Genres)
            .WithMany(e => e.Reviewers)
            .UsingEntity(j => j.ToTable("ReviewerGenres"));
    }

    private void OutletConfiguration(EntityTypeBuilder<Outlet> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Name).IsRequired().HasMaxLength(100);

        builder.HasIndex(e => e.Name).IsUnique();

        builder
            .HasMany(e => e.Reviewers)
            .WithOne(e => e.Outlet)
            .HasForeignKey(e => e.OutletId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Materials)
            .WithOne(e => e.Outlet)
            .HasForeignKey(e => e.OutletId)
            .OnDelete(DeleteBehavior.SetNull);
    }

    private void ReviewerOutletConfiguration(EntityTypeBuilder<ReviewerOutlet> builder) =>
        builder.HasKey(e => new { e.ReviewerId, e.OutletId });

    private void BadgeConfiguration(EntityTypeBuilder<Badge> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(250);
        builder.Property(e => e.TitleEn).HasMaxLength(250);

        builder.HasIndex(e => e.Title).IsUnique();

        builder
            .HasMany(e => e.Reviewers)
            .WithOne(e => e.Badge)
            .HasForeignKey(e => e.BadgeId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private void ReviewerBadgeConfiguration(EntityTypeBuilder<ReviewerBadge> builder)
    {
        builder.HasKey(e => new { e.ReviewerId, e.BadgeId });

        builder.Property(e => e.AwardedAt).HasDefaultValueSql("SYSUTCDATETIME()");
    }

    private void GenreConfiguration(EntityTypeBuilder<Genre> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(100);

        builder.HasIndex(e => e.Title).IsUnique();

        builder
            .HasMany(e => e.Games)
            .WithMany(e => e.Genres)
            .UsingEntity(j => j.ToTable("GameGenres"));
    }

    private void GameConfiguration(EntityTypeBuilder<Game> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(250);

        builder
            .HasMany(e => e.Materials)
            .WithOne(e => e.Game)
            .HasForeignKey(e => e.GameId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private void MaterialConfiguration(EntityTypeBuilder<Material> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(250);
        // 800 символов nvarchar — 1600 байт: укладывается в лимит ключа индекса SQL Server (1700 байт).
        builder.Property(e => e.Url).IsRequired().HasMaxLength(800);
        builder.Property(e => e.Format).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.OriginalScore).HasPrecision(3, 1);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => e.Url).IsUnique();

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Materials_OriginalScore", "[OriginalScore] BETWEEN 0 AND 10"));
    }

    private void ReviewConfiguration(EntityTypeBuilder<Review> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Text).IsRequired();
        builder.Property(e => e.Score).IsRequired();
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        // Один отзыв от пользователя на одного обзорщика; новое мнение — правка существующего отзыва.
        builder.HasIndex(e => new { e.UserId, e.ReviewerId }).IsUnique();

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Reviews_Score", "[Score] BETWEEN 1 AND 10"));

        // Что материалы принадлежат тому же обзорщику, что и отзыв, проверяется в сервисном слое.
        builder
            .HasMany(e => e.Materials)
            .WithMany(e => e.Reviews)
            .UsingEntity(j => j.ToTable("ReviewMaterials"));

        builder
            .HasMany(e => e.CriterionScores)
            .WithOne(e => e.Review)
            .HasForeignKey(e => e.ReviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private void CriterionConfiguration(EntityTypeBuilder<Criterion> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(250);
        builder.Property(e => e.TitleEn).HasMaxLength(250);

        builder
            .HasMany(e => e.Scores)
            .WithOne(e => e.Criterion)
            .HasForeignKey(e => e.CriterionId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private void ReviewCriterionScoreConfiguration(EntityTypeBuilder<ReviewCriterionScore> builder)
    {
        builder.HasKey(e => new { e.ReviewId, e.CriterionId });

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_ReviewCriterionScores_Score", "[Score] BETWEEN 0 AND 100"));
    }

    // Заявка удаляется вместе с автором. Жанры заявки — отдельная связь, у жанра обратной навигации нет.
    private void ReviewerSuggestionConfiguration(EntityTypeBuilder<ReviewerSuggestion> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.FullName).IsRequired().HasMaxLength(250);
        builder.Property(e => e.Note).HasMaxLength(1000);
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => new { e.Status, e.CreatedAt });

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Genres)
            .WithMany()
            .UsingEntity(j => j.ToTable("ReviewerSuggestionGenres"));
    }

    // Запрос удаляется вместе с автором или профилем. Ждать решения может только один запрос пользователя.
    private void ReviewerClaimConfiguration(EntityTypeBuilder<ReviewerClaim> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Note).IsRequired().HasMaxLength(1000);
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => e.UserId).IsUnique().HasFilter("[Status] = 'Pending'");
        builder.HasIndex(e => new { e.Status, e.CreatedAt });

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.Reviewer)
            .WithMany()
            .HasForeignKey(e => e.ReviewerId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    // Тексты новости — nvarchar(max): длину ограничивает NewsAppService. Список новостей идёт по дате, новые сверху.
    private void NewsArticleConfiguration(EntityTypeBuilder<NewsArticle> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.TitleEn).HasMaxLength(200);
        builder.Property(e => e.Text).IsRequired();
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => e.CreatedAt);
    }

    // Общий первичный ключ с NewsArticles: одна обложка на новость, удаляется вместе с ней.
    private void NewsCoverConfiguration(EntityTypeBuilder<NewsCover> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Content).IsRequired();
        builder.Property(e => e.ContentType).IsRequired().HasMaxLength(50);

        builder
            .HasOne<NewsArticle>()
            .WithOne()
            .HasForeignKey<NewsCover>(e => e.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }

    // Общий первичный ключ с Users: одна аватарка на пользователя, удаляется вместе с ним.
    private void UserAvatarConfiguration(EntityTypeBuilder<UserAvatar> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Content).IsRequired();
        builder.Property(e => e.ContentType).IsRequired().HasMaxLength(50);

        builder
            .HasOne<User>()
            .WithOne()
            .HasForeignKey<UserAvatar>(e => e.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }

    // Номинация удаляется вместе с автором, обзорщиком или знаком. Один пользователь номинирует обзорщика
    // на знак только раз; очередь модерации группирует номинации по паре «обзорщик + знак».
    private void BadgeNominationConfiguration(EntityTypeBuilder<BadgeNomination> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => new { e.UserId, e.ReviewerId, e.BadgeId }).IsUnique();
        builder.HasIndex(e => new { e.ReviewerId, e.BadgeId });

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.Reviewer)
            .WithMany()
            .HasForeignKey(e => e.ReviewerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.Badge)
            .WithMany()
            .HasForeignKey(e => e.BadgeId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    // Заявка удаляется вместе с автором, обзорщиком или игрой. Поля — как у материала (Materials).
    private void MaterialSuggestionConfiguration(EntityTypeBuilder<MaterialSuggestion> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(250);
        builder.Property(e => e.Url).IsRequired().HasMaxLength(800);
        builder.Property(e => e.Format).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => new { e.Status, e.CreatedAt });

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.Reviewer)
            .WithMany()
            .HasForeignKey(e => e.ReviewerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.Game)
            .WithMany()
            .HasForeignKey(e => e.GameId)
            .OnDelete(DeleteBehavior.Cascade);

        // Без каскада в базе: SQL Server не даст второй путь Users → Reviews → MaterialSuggestions рядом с прямым
        // Users → MaterialSuggestions. Заявки автора и так удаляются вместе с ним, а при удалении самого отзыва
        // ReviewService удаляет его заявки сам.
        builder
            .HasOne(e => e.Review)
            .WithMany(e => e.MaterialSuggestions)
            .HasForeignKey(e => e.ReviewId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    // Голоса и комментарии удаляются вместе с отзывом. Каскада от пользователя у них нет: SQL Server не даст второй путь
    // Users → Reviews → … рядом с прямым Users → …. При удалении аккаунта их убирает UserService.
    private void ReviewVoteConfiguration(EntityTypeBuilder<ReviewVote> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Type).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => new { e.ReviewId, e.UserId }).IsUnique();

        builder
            .HasOne(e => e.Review)
            .WithMany(e => e.Votes)
            .HasForeignKey(e => e.ReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    private void ReviewCommentConfiguration(EntityTypeBuilder<ReviewComment> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Text).IsRequired().HasMaxLength(2000);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => new { e.ReviewId, e.ParentId, e.CreatedAt });

        builder
            .HasOne(e => e.Review)
            .WithMany(e => e.Comments)
            .HasForeignKey(e => e.ReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        // Ссылка на ту же таблицу: каскад SQL Server здесь не допускает. Ответы убирает ReviewCommentService.
        builder
            .HasOne(e => e.Parent)
            .WithMany(e => e.Replies)
            .HasForeignKey(e => e.ParentId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    private void ReviewCommentVoteConfiguration(EntityTypeBuilder<ReviewCommentVote> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Type).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(e => new { e.CommentId, e.UserId }).IsUnique();

        builder
            .HasOne(e => e.Comment)
            .WithMany(e => e.Votes)
            .HasForeignKey(e => e.CommentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }

    // Каскад — только от комментария: путей Reviews → Reports и Reviews → ReviewComments → Reports (а с ними и Users)
    // SQL Server вместе не допускает. Остальные жалобы убирают ReviewService и UserService.
    private void ReportConfiguration(EntityTypeBuilder<Report> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).IsRequired();
        builder.Property(e => e.Reason).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Text).HasMaxLength(1000);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Reports_Target",
            "(CASE WHEN [ReviewId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [CommentId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AvatarUserId] IS NULL THEN 0 ELSE 1 END) = 1"));

        // Один пользователь — одна жалоба на одно и то же. Строки без этой ссылки индекс пропускает (IS NOT NULL).
        builder.HasIndex(e => new { e.ReviewId, e.ReporterId }).IsUnique();
        builder.HasIndex(e => new { e.CommentId, e.ReporterId }).IsUnique();
        builder.HasIndex(e => new { e.AvatarUserId, e.ReporterId }).IsUnique();
        builder.HasIndex(e => e.DismissedAt);

        builder
            .HasOne(e => e.Reporter)
            .WithMany()
            .HasForeignKey(e => e.ReporterId)
            .OnDelete(DeleteBehavior.NoAction);

        builder
            .HasOne(e => e.Review)
            .WithMany()
            .HasForeignKey(e => e.ReviewId)
            .OnDelete(DeleteBehavior.NoAction);

        builder
            .HasOne(e => e.Comment)
            .WithMany(e => e.Reports)
            .HasForeignKey(e => e.CommentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.AvatarUser)
            .WithMany()
            .HasForeignKey(e => e.AvatarUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
    #endregion
}