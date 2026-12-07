FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY services/api/PharmaWms.Domain/PharmaWms.Domain.csproj services/api/PharmaWms.Domain/
COPY services/api/PharmaWms.Application/PharmaWms.Application.csproj services/api/PharmaWms.Application/
COPY services/api/PharmaWms.Infrastructure/PharmaWms.Infrastructure.csproj services/api/PharmaWms.Infrastructure/
COPY services/api/PharmaWms.Agents/PharmaWms.Agents.csproj services/api/PharmaWms.Agents/
COPY services/api/PharmaWms.Api/PharmaWms.Api.csproj services/api/PharmaWms.Api/

RUN dotnet restore services/api/PharmaWms.Api/PharmaWms.Api.csproj

COPY services/api/ services/api/
RUN dotnet publish services/api/PharmaWms.Api/PharmaWms.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PharmaWms.Api.dll"]
