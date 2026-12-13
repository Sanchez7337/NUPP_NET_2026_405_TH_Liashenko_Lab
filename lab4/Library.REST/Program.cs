using Library.Common.Services;
using Library.Infrastructure;
using Library.Infrastructure.Repositories;
using Library.Infrastructure.Services;
using Library.REST.Filters;
using Microsoft.EntityFrameworkCore;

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

builder.Services.AddSwaggerGen();

var app = builder.Build();

// Схема — з міграції третьої лабораторної; файл бази лежить у репозиторії поруч із застосунком.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<LibraryContext>().Database.Migrate();
}

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Бібліотека REST API v1");
    options.DocumentTitle = "Бібліотека — REST API (лабораторна робота №4)";
});

app.MapControllers();

app.Run();
