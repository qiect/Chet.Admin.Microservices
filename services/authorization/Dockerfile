FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
RUN apt-get update \
    && apt-get install --no-install-recommends --yes curl \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["Directory.Build.props", "./"]
COPY ["Directory.Packages.props", "./"]
COPY ["global.json", "./"]
COPY [".editorconfig", "./"]
COPY ["packages/building-blocks/", "./packages/building-blocks/"]
COPY ["packages/contracts/", "./packages/contracts/"]
COPY ["services/authorization/", "./services/authorization/"]

RUN dotnet restore "services/authorization/src/Chet.Admin.Authorization.Api/Chet.Admin.Authorization.Api.csproj"

RUN dotnet publish "services/authorization/src/Chet.Admin.Authorization.Api/Chet.Admin.Authorization.Api.csproj" \
    --configuration $BUILD_CONFIGURATION --output /app/publish --no-restore /p:UseAppHost=false

FROM runtime AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Chet.Admin.Authorization.Api.dll"]
