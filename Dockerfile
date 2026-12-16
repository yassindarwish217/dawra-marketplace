# Builds the Dawra web app. docker compose up runs it next to SQL Server.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Marketplace.csproj ./
RUN dotnet restore Marketplace.csproj
COPY . .
RUN dotnet publish Marketplace.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Marketplace.dll"]
