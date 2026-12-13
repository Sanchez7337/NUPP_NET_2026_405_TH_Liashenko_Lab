using Library.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Контекст і модель — з третьої лабораторної; файл SQLite лежить у папці database/ рішеня lab4.
var databaseFile = LibraryDatabase.Resolve();
LibraryDatabase.EnsureFolder(databaseFile);

builder.Services.AddDbContext<LibraryContext>(options => options.UseSqlite($"Data Source={databaseFile}"));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
