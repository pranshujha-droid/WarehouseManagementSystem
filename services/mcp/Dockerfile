FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY services/api/PharmaWms.Domain/PharmaWms.Domain.csproj services/api/PharmaWms.Domain/
COPY services/api/PharmaWms.Application/PharmaWms.Application.csproj services/api/PharmaWms.Application/
COPY services/api/PharmaWms.Infrastructure/PharmaWms.Infrastructure.csproj services/api/PharmaWms.Infrastructure/
COPY services/mcp/PharmaWms.McpServer/PharmaWms.McpServer.csproj services/mcp/PharmaWms.McpServer/

RUN dotnet restore services/mcp/PharmaWms.McpServer/PharmaWms.McpServer.csproj

COPY services/api/PharmaWms.Domain/ services/api/PharmaWms.Domain/
COPY services/api/PharmaWms.Application/ services/api/PharmaWms.Application/
COPY services/api/PharmaWms.Infrastructure/ services/api/PharmaWms.Infrastructure/
COPY services/mcp/PharmaWms.McpServer/ services/mcp/PharmaWms.McpServer/

RUN dotnet publish services/mcp/PharmaWms.McpServer/PharmaWms.McpServer.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PharmaWms.McpServer.dll"]
