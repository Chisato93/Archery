FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Api/Archery.Api.csproj Api/
RUN dotnet restore Api/Archery.Api.csproj
COPY Api/ Api/
RUN dotnet publish Api/Archery.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8000
EXPOSE 8000
USER $APP_UID
ENTRYPOINT ["dotnet", "Archery.Api.dll"]
