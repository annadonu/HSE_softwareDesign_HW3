FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Gateway.Host.csproj", "./"]
RUN dotnet restore "Gateway.Host.csproj"
COPY . .
RUN dotnet publish "Gateway.Host.csproj" -c Release -o /out --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /out .
ENTRYPOINT ["dotnet", "Gateway.Host.dll"]
