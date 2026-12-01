# Bouwen vanuit de hoofdmap van de repository:  docker build -f src/TakenPlanner.Web/Dockerfile -t takenplanner-web .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/TakenPlanner.Core/ src/TakenPlanner.Core/
COPY src/TakenPlanner.Web/ src/TakenPlanner.Web/
RUN dotnet publish src/TakenPlanner.Web -c Release -o /app -p:DebugType=none

FROM mcr.microsoft.com/dotnet/aspnet:8.0
RUN apt-get update && apt-get install -y --no-install-recommends tzdata && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /data && chown app:app /data
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    TakenPlanner__DataFolder=/data \
    TakenPlanner__TimeZone=Europe/Amsterdam \
    TZ=Europe/Amsterdam
VOLUME /data
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "TakenPlanner.Web.dll"]
