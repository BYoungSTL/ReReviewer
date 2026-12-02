using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ReReviewer.ApiDocs;
using ReReviewer.Application.Interfaces;
using ReReviewer.Application.Services;
using ReReviewer.Data;
using ReReviewer.Data.CRUD;
using ReReviewer.Data.Interfaces;
using ReReviewer.Middleware;
using ReReviewer.Security;
using Scalar.AspNetCore;


namespace ReReviewer
{
    public class Startup(IConfiguration configuration)
    {
        public IConfiguration Configuration { get; } = configuration;

        public void ConfigureServices(IServiceCollection services)
        {
            services.AddOptions();

            services.AddMvc();
            services.AddCors(options =>
            {
                options.AddPolicy("_origins",
                    policy =>
                    {
                        //Local server and front-end
                        policy.WithOrigins("http://localhost:5173",
                            "https://localhost:7107").AllowAnyHeader().AllowAnyMethod();
                    });
            });

            GetConfigs(services);
            AddServices(services);
            ConfigureDatabase(services);
            
            // Обязательность полей проверяют AppService'ы (ValidationException → 400). Неявный [Required]
            // для не-nullable строк отключён: иначе, например, жанр во вложенном списке игры без Title,
            // где нужен только Id, отклонялся бы ещё до сервиса.
            services.AddControllers(options =>
                {
                    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                    options.Conventions.Add(new SuccessResponseConvention());
                })
                // Числа только числами: по умолчанию принимается и "8", и тогда в OpenAPI у каждого числа
                // тип integer | string, а в сгенерированном клиенте фронтенда — number | string.
                .AddJsonOptions(options => options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict);
            // Генератор OpenAPI строит схемы по этим настройкам, а не по настройкам MVC выше.
            services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
            // api/auth/login, а не api/Auth/login: и в документации, и в ссылках из CreatedAtAction.
            services.AddRouting(options => options.LowercaseUrls = true);

            // Встроенный генератор OpenAPI (документ по контроллерам), интерфейс — Scalar (см. Configure).
            services.AddOpenApi(options =>
            {
                options.AddDocumentTransformer<ApiDocumentTransformer>();
                options.AddOperationTransformer<AuthorizationOperationTransformer>();
            });

            ConfigureAuthentication(services);
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            // Первым звеном, чтобы ловить исключения из всех следующих, включая контроллеры.
            // Заменяет и страницу ошибок для разработчика: в Development подробности уходят в ответ.
            app.UseMiddleware<ExceptionHandlingMiddleware>();

            if (!env.IsDevelopment())
                app.UseHsts();

            app.UseHttpsRedirection();
            app.UseDefaultFiles();
            app.UseStaticFiles();

            // CORS — между маршрутизацией и авторизацией, как требует ASP.NET Core.
            app.UseRouting();
            app.UseCors("_origins");
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                // Маршруты задаются атрибутами контроллеров (см. BaseController).
                endpoints.MapControllers();

                // Документация только в Development: документ на /openapi/v1.json, интерфейс на /scalar.
                // Токен в Scalar сохраняется в браузере и переживает перезагрузку страницы.
                if (env.IsDevelopment())
                {
                    endpoints.MapOpenApi();
                    endpoints.MapScalarApiReference(options => options
                        .WithTitle("ReReviewer API")
                        .AddPreferredSecuritySchemes([ApiDocumentTransformer.BearerSchemeName])
                        .EnablePersistentAuthentication());
                }
            });
        }

        private static void AddServices(IServiceCollection services)
        {
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IRoleService, RoleService>();
            services.AddScoped<IReviewerService, ReviewerService>();
            services.AddScoped<IOutletService, OutletService>();
            services.AddScoped<IBadgeService, BadgeService>();
            services.AddScoped<IGenreService, GenreService>();
            services.AddScoped<IGameService, GameService>();
            services.AddScoped<IMaterialService, MaterialService>();
            services.AddScoped<ICriterionService, CriterionService>();
            services.AddScoped<IReviewService, ReviewService>();
            services.AddScoped<IReviewerSuggestionService, ReviewerSuggestionService>();
            services.AddScoped<IReviewerClaimService, ReviewerClaimService>();
            services.AddScoped<IBadgeNominationService, BadgeNominationService>();
            services.AddScoped<IMaterialSuggestionService, MaterialSuggestionService>();
            services.AddScoped<IReviewVoteService, ReviewVoteService>();
            services.AddScoped<IReviewCommentService, ReviewCommentService>();
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<INewsService, NewsService>();

            services.AddScoped<IUserAppService, UserAppService>();
            services.AddScoped<IRoleAppService, RoleAppService>();
            services.AddScoped<IReviewerAppService, ReviewerAppService>();
            services.AddScoped<IOutletAppService, OutletAppService>();
            services.AddScoped<IBadgeAppService, BadgeAppService>();
            services.AddScoped<IGenreAppService, GenreAppService>();
            services.AddScoped<IGameAppService, GameAppService>();
            services.AddScoped<IMaterialAppService, MaterialAppService>();
            services.AddScoped<ICriterionAppService, CriterionAppService>();
            services.AddScoped<IReviewAppService, ReviewAppService>();
            services.AddScoped<IReviewerRequestAppService, ReviewerRequestAppService>();
            services.AddScoped<IBadgeNominationAppService, BadgeNominationAppService>();
            services.AddScoped<IMaterialSuggestionAppService, MaterialSuggestionAppService>();
            services.AddScoped<IReviewVoteAppService, ReviewVoteAppService>();
            services.AddScoped<IReviewCommentAppService, ReviewCommentAppService>();
            services.AddScoped<IReportAppService, ReportAppService>();
            services.AddScoped<INewsAppService, NewsAppService>();
            services.AddScoped<IAuthAppService, AuthAppService>();

            services.AddSingleton<IJwtTokenService, JwtTokenService>();
        }

        // Без корректных настроек JWT сервер не стартует, а не падает на первом входе.
        private void GetConfigs(IServiceCollection services) =>
            services.AddOptions<JwtOptions>()
                .Bind(Configuration.GetSection(JwtOptions.SectionName))
                .Validate(jwt => !string.IsNullOrWhiteSpace(jwt.Issuer) && !string.IsNullOrWhiteSpace(jwt.Audience),
                    "Jwt:Issuer and Jwt:Audience must be set.")
                .Validate(jwt => Encoding.UTF8.GetByteCount(jwt.SigningKey) >= JwtOptions.MinSigningKeyBytes,
                    $"Jwt:SigningKey must be at least {JwtOptions.MinSigningKeyBytes} bytes. "
                    + "Set it with dotnet user-secrets or the Jwt__SigningKey environment variable.")
                .Validate(jwt => jwt.LifetimeMinutes > 0, "Jwt:LifetimeMinutes must be positive.")
                .ValidateOnStart();

        private static void ConfigureAuthentication(IServiceCollection services)
        {
            services.AddAuthorization();
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

            // Параметры проверки берутся из JwtOptions при первом запросе, а не при сборке сервисов,
            // поэтому dotnet ef и другие инструменты, собирающие хост без ключа, не падают.
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
                {
                    var jwt = jwtOptions.Value;

                    // Claims не переименовываются: sub, name и role остаются как в токене (см. JwtTokenService).
                    bearer.MapInboundClaims = false;
                    bearer.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwt.Audience,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromMinutes(1),
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = jwt.CreateSigningKey(),
                        NameClaimType = JwtRegisteredClaimNames.Name,
                        RoleClaimType = "role"
                    };

                    // Токен действует до истечения срока, а заблокированный или удалённый пользователь должен
                    // потерять доступ сразу, как и сеансы, открытые до смены пароля. Поэтому на каждом запросе
                    // с токеном проверяется аккаунт и время выдачи токена (iat).
                    bearer.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = async context =>
                        {
                            var users = context.HttpContext.RequestServices.GetRequiredService<IUserAppService>();
                            var subject = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                            var issuedAt = context.SecurityToken is JsonWebToken token ? token.IssuedAt : DateTime.MinValue;

                            if (!Guid.TryParse(subject, out var userId) || !await users.AcceptsTokenAsync(userId, issuedAt))
                                context.Fail("The account is blocked, no longer exists or changed its password.");
                        }
                    };
                });
        }

        private void ConfigureDatabase(IServiceCollection services)
        {
            var connectionString = Configuration.GetConnectionString("ReReviewerDB");
            services.AddDbContext<ReReviewerDbContext>(options => options
                .UseLazyLoadingProxies()
                .UseSqlServer(connectionString));
        }
    }
}