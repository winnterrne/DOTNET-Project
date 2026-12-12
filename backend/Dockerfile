FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Cache NuGet restore layer
COPY DFGymCenter.slnx ./
COPY src/DFGymCenter.Domain/DFGymCenter.Domain.csproj src/DFGymCenter.Domain/
COPY src/DFGymCenter.Application/DFGymCenter.Application.csproj src/DFGymCenter.Application/
COPY src/DFGymCenter.Infrastructure/DFGymCenter.Infrastructure.csproj src/DFGymCenter.Infrastructure/
COPY src/DFGymCenter.API/DFGymCenter.API.csproj src/DFGymCenter.API/
RUN dotnet restore src/DFGymCenter.API/DFGymCenter.API.csproj

# Copy source and publish
COPY src/ src/
RUN dotnet publish src/DFGymCenter.API/DFGymCenter.API.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV PORT=5111
EXPOSE 5111

COPY --from=build /app/publish .
ENTRYPOINT ["sh", "-c", "export ASPNETCORE_URLS=${ASPNETCORE_URLS:-http://+:${PORT:-5111}}; exec dotnet DFGymCenter.API.dll"]
