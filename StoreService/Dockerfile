FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["StoreService.Models/StoreService.Models.csproj", "StoreService.Models/"]
COPY ["StoreService.UseCases/StoreService.UseCases.csproj", "StoreService.UseCases/"]
COPY ["StoreService.Infrastructure/StoreService.Infrastructure.csproj", "StoreService.Infrastructure/"]
COPY ["StoreService.Presentation/StoreService.Presentation.csproj", "StoreService.Presentation/"]
COPY ["StoreService.Host/StoreService.Host.csproj", "StoreService.Host/"]
RUN dotnet restore "StoreService.Host/StoreService.Host.csproj"
COPY . .
RUN dotnet publish "StoreService.Host/StoreService.Host.csproj" -c Release -o /out --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /out .
ENTRYPOINT ["dotnet", "StoreService.Host.dll"]
