using System.Security.Claims;
using Library.Common.Services;
using Library.Infrastructure;
using Library.Infrastructure.Models;
using Library.Infrastructure.Repositories;
using Library.Infrastructure.Security;
using Library.Infrastructure.Services;
using Library.REST.Filters;
using Library.REST.Security;
using Library.REST.Swagger;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Три рівні: контролер -> CRUD-сервіс -> репозиторій -> DbContext -> SQLite.
// Усе це реєструється у контейнері ASP.NET Core і впроваджується у контролери через конструктор.
builder.Services.AddControllers(options => options.Filters.Add<DbUpdateExceptionFilter>());

var databaseFile = LibraryDatabase.Resolve();
LibraryDatabase.EnsureFolder(databaseFile);

builder.Services.AddDbContext<LibraryContext>(options => options.UseSqlite($"Data Source={databaseFile}"));
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped(typeof(IDbRepository<>), typeof(Repository<>));
builder.Services.AddScoped(typeof(ICrudServiceAsync<>), typeof(EfCrudServiceAsync<>));

// Служби Identity: UserManager і RoleManager працюють із тим самим LibraryContext,
// тож таблиці AspNetUsers/AspNetRoles живуть поруч із таблицями бібліотеки.
builder.Services.AddIdentityCore<UserModel>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<LibraryContext>()
    .AddDefaultTokenProviders();

// AddIdentityCore не реєструє SignInManager, а саме він уміє перевіряти пароль разом
// із блокуванням після повторних невдалих спроб (CheckPasswordSignInAsync).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<SignInManager<UserModel>>();

builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = true;
    options.User.RequireUniqueEmail = true;
});

// Ключ підпису читається одразу: краще впасти на старті з ясною помилкою,
// ніж підписувати токени відсутнім або закоротким секретом.
var signingKey = JwtSettings.SigningKey(builder.Configuration);

builder.Services.AddSingleton<ITokenService, TokenService>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.Name
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Бібліотека REST API",
        Version = "v1",
        Description = "Лабораторна робота №5: ASP.NET Core Identity + JWT. Токен отримуєте з POST /api/auth/login " +
                      "і вставляєте в кнопку Authorize; публічні кінцеві точки працюють без нього."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Вставте JWT-токен; слово Bearer писати не потрібно."
    });

    options.OperationFilter<AuthorizationSecurityFilter>();
});

var app = builder.Build();

// Схема — із міграцій третьої та п'ятої лабораторних; файл бази лежить у репозиторії поруч із застосунком.
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<LibraryContext>();

    context.Database.Migrate();

    await IdentitySeeder.SeedAsync(
        services.GetRequiredService<UserManager<UserModel>>(),
        services.GetRequiredService<RoleManager<IdentityRole>>(),
        services.GetRequiredService<IDbRepository<Library.Infrastructure.Models.ReaderModel>>(),
        services.GetRequiredService<ILogger<Program>>());
}

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Бібліотека REST API v1");
    options.DocumentTitle = "Бібліотека — REST API (лабораторна робота №5)";
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
