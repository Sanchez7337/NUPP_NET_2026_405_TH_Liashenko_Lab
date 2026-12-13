# Образ REST API для лабораторної №5: збірка в SDK, запуск у aspnet-рантаймі.
# Контекст збірки — папка lab5 (див. render.yaml у корені репозиторія).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish Library.REST/Library.REST.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Каталог містить файл бази з лабораторної: міграції та сіву Identity застосунок
# виконує сам на старті, тож розгорнута версія одразу має ролі й облікові записи.
COPY database/library.db database/library.db

# Хмарна платформа вказує порт у змінній PORT; локально launchSettings не діють.
EXPOSE 10000
ENTRYPOINT ["sh", "-c", "dotnet Library.REST.dll --urls http://+:${PORT:-10000}"]