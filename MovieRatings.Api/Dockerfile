FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY MovieRatings.Api/MovieRatings.Api.csproj MovieRatings.Api/
RUN dotnet restore MovieRatings.Api/MovieRatings.Api.csproj
COPY MovieRatings.Api/. MovieRatings.Api/
WORKDIR /src/MovieRatings.Api
RUN dotnet publish MovieRatings.Api.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MovieRatings.Api.dll"]
