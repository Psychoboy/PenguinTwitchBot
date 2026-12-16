FROM --platform=$BUILDPLATFORM node:26-slim AS web
WORKDIR /src/PenguinTwitchBot.Web
COPY PenguinTwitchBot.Web/package.json PenguinTwitchBot.Web/package-lock.json ./
# npm ci generates the API types from these.
COPY PenguinTwitchBot.Web/scripts ./scripts
COPY PenguinTwitchBot.Web/openapi ./openapi
RUN npm ci
COPY PenguinTwitchBot.Web/ ./
RUN npm run build

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
ARG VERSION=0.0.0
WORKDIR /src
COPY . .
COPY --from=web /src/PenguinTwitchBot/wwwroot/app PenguinTwitchBot/wwwroot/app
RUN dotnet publish PenguinTwitchBot/PenguinTwitchBot.csproj -c Release --os linux -a $TARGETARCH --self-contained false \
      -p:Version=$VERSION -p:InformationalVersion=$VERSION -o /app \
    && rm -rf /app/Data /app/data /app/Logs \
    && ln -s /data/Data /app/Data && ln -s /data/Data /app/data && ln -s /data/Logs /app/Logs

FROM mcr.microsoft.com/dotnet/aspnet:11.0
# yt-dlp, which the bot downloads to play Twitch clips, is a Python program.
RUN apt-get update && apt-get install -y --no-install-recommends python3 && rm -rf /var/lib/apt/lists/*
COPY --from=build /app /app
COPY packaging/docker/entrypoint.sh /entrypoint.sh
VOLUME /data
EXPOSE 5000
ENTRYPOINT ["/entrypoint.sh"]
