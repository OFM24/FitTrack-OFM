FROM node:24-alpine AS front
WORKDIR /repo/web
COPY web/package.json web/package-lock.json ./
COPY web/vendor/ vendor/
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilacion
WORKDIR /repo
COPY Directory.Build.props nuget.config ./
COPY paquetes/ paquetes/
COPY src/FitTrack.Domain/*.csproj src/FitTrack.Domain/
COPY src/FitTrack.Application/*.csproj src/FitTrack.Application/
COPY src/FitTrack.Strava/*.csproj src/FitTrack.Strava/
COPY src/Artifact.FitTrack.MySql/*.csproj src/Artifact.FitTrack.MySql/
COPY src/FitTrack.Api/*.csproj src/FitTrack.Api/
RUN dotnet restore src/FitTrack.Api
COPY src/ src/
COPY --from=front /repo/src/FitTrack.Api/wwwroot src/FitTrack.Api/wwwroot
RUN dotnet publish src/FitTrack.Api -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilacion /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FitTrack.Api.dll"]
