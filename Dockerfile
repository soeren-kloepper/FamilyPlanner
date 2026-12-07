FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["FamilyPlanner.slnx", "./"]
COPY ["src/FamilyPlanner.Domain/FamilyPlanner.Domain.csproj", "src/FamilyPlanner.Domain/"]
COPY ["src/FamilyPlanner.Shared/FamilyPlanner.Shared.csproj", "src/FamilyPlanner.Shared/"]
COPY ["src/FamilyPlanner.Application/FamilyPlanner.Application.csproj", "src/FamilyPlanner.Application/"]
COPY ["src/FamilyPlanner.Infrastructure/FamilyPlanner.Infrastructure.csproj", "src/FamilyPlanner.Infrastructure/"]
COPY ["src/FamilyPlanner.Client/FamilyPlanner.Client.csproj", "src/FamilyPlanner.Client/"]
COPY ["src/FamilyPlanner.Web/FamilyPlanner.Web.csproj", "src/FamilyPlanner.Web/"]

RUN dotnet restore "src/FamilyPlanner.Web/FamilyPlanner.Web.csproj"

COPY src/ src/
RUN dotnet publish "src/FamilyPlanner.Web/FamilyPlanner.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false \
    && test -f /app/publish/wwwroot/_framework/blazor.web.js

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "FamilyPlanner.Web.dll"]
