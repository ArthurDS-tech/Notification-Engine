# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy solution file
COPY NotificationEngine.sln .

# Copy project files
COPY src/NotificationEngine.Domain/NotificationEngine.Domain.csproj src/NotificationEngine.Domain/
COPY src/NotificationEngine.Application/NotificationEngine.Application.csproj src/NotificationEngine.Application/
COPY src/NotificationEngine.Infrastructure/NotificationEngine.Infrastructure.csproj src/NotificationEngine.Infrastructure/
COPY src/NotificationEngine.DashboardApi/NotificationEngine.DashboardApi.csproj src/NotificationEngine.DashboardApi/

# Restore dependencies
RUN dotnet restore src/NotificationEngine.DashboardApi/NotificationEngine.DashboardApi.csproj

# Copy source code
COPY src/ src/

# Build and publish
RUN dotnet publish src/NotificationEngine.DashboardApi/NotificationEngine.DashboardApi.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Install curl for health checks
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

# Copy published app
COPY --from=build /app/publish .

# Create logs directory
RUN mkdir -p logs

# Set environment variables
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080

# Health check
HEALTHCHECK --interval=30s --timeout=10s --start-period=60s --retries=3 \
    CMD curl -f http://localhost:8080/health || exit 1

# Expose port
EXPOSE 8080

# Run the application
ENTRYPOINT ["dotnet", "NotificationEngine.DashboardApi.dll"]