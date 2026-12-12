FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY samples/Databases.Api/Databases.Api.csproj samples/Databases.Api/
RUN dotnet restore samples/Databases.Api/Databases.Api.csproj
COPY samples/Databases.Api/Program.cs samples/Databases.Api/
RUN dotnet publish samples/Databases.Api/Databases.Api.csproj --no-restore -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
ENTRYPOINT ["dotnet", "Databases.Api.dll"]
