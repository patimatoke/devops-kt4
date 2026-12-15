FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ProductApi.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
HEALTHCHECK --interval=3s --timeout=3s --start-period=5s --retries=10 CMD ["dotnet", "ProductApi.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "ProductApi.dll"]
