# Application runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

# Build JavaScript and CSS assets
FROM node:26-bookworm-slim AS assets
WORKDIR /src/Edubase.Web.UI
COPY ["Edubase.Web.UI/package.json","Edubase.Web.UI/package-lock.json","./"]
RUN npm ci
COPY Edubase.Web.UI/ ./
RUN npm run buildCi

# Restore .NET dependencies and prepare application source
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["nuget.config","."]
COPY ["Edubase.Web.UI/Edubase.Web.UI.csproj","Edubase.Web.UI/"]
COPY ["Edubase.Common/Edubase.Common.csproj","Edubase.Common/"]
COPY ["Edubase.Data/Edubase.Data.csproj","Edubase.Data/"]
COPY ["Edubase.Services.Texuna/Edubase.Services.Texuna.csproj","Edubase.Services.Texuna/"]
COPY ["Edubase.Services/Edubase.Services.csproj","Edubase.Services/"]
COPY ["Edubase.Web.Resources/Edubase.Web.Resources.csproj","Edubase.Web.Resources/"]

RUN dotnet restore "./Edubase.Web.UI/Edubase.Web.UI.csproj"

COPY . .

# Copy compiled frontend assets
COPY --from=assets /src/Edubase.Web.UI/wwwroot/assets/scripts/ ./Edubase.Web.UI/wwwroot/assets/scripts/
COPY --from=assets /src/Edubase.Web.UI/wwwroot/stylesheets/ ./Edubase.Web.UI/wwwroot/stylesheets/

# Build and publish the application
FROM build AS publish
WORKDIR /src/Edubase.Web.UI
RUN dotnet publish "./Edubase.Web.UI.csproj" \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# Final deployable application image
FROM base AS final
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Edubase.Web.UI.dll"]
