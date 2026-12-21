# syntax=docker/dockerfile:1
# Multi-stage image for the API (src/). Build context = this folder.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduHub.MiniApi.csproj src/
RUN dotnet restore src/EduHub.MiniApi.csproj
COPY src/ src/
RUN dotnet publish src/EduHub.MiniApi.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "EduHub.MiniApi.dll"]
