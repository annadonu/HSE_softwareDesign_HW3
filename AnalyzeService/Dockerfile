FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["AnalyzeService.Models/AnalyzeService.Models.csproj", "AnalyzeService.Models/"]
COPY ["AnalyzeService.UseCases/AnalyzeService.UseCases.csproj", "AnalyzeService.UseCases/"]
COPY ["AnalyzeService.Infrastructure/AnalyzeService.Infrastructure.csproj", "AnalyzeService.Infrastructure/"]
COPY ["AnalyzeService.Presentation/AnalyzeService.Presentation.csproj", "AnalyzeService.Presentation/"]
COPY ["AnalyzeService.Host/AnalyzeService.Host.csproj", "AnalyzeService.Host/"]
RUN dotnet restore "AnalyzeService.Host/AnalyzeService.Host.csproj"
COPY . .
RUN dotnet publish "AnalyzeService.Host/AnalyzeService.Host.csproj" -c Release -o /out --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /out .
ENTRYPOINT ["dotnet", "AnalyzeService.Host.dll"]
