# syntax=docker/dockerfile:1

# ---- web interface ---------------------------------------------------------
# Only files that run in the browser come out of this stage: neither Node nor a package is in the final image.
FROM node:26-alpine AS ui
WORKDIR /ui
COPY ui/package.json ui/package-lock.json ui/.npmrc ./
RUN npm ci --no-audit --no-fund
COPY ui/ ./
RUN npm run build

# ---- build -----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Winnow.Core/Winnow.Core.csproj src/Winnow.Core/
COPY src/Winnow.Infrastructure/Winnow.Infrastructure.csproj src/Winnow.Infrastructure/
COPY src/Winnow.Web/Winnow.Web.csproj src/Winnow.Web/
RUN dotnet restore src/Winnow.Web/Winnow.Web.csproj
COPY src/ src/
COPY --from=ui /src/Winnow.Web/wwwroot/ src/Winnow.Web/wwwroot/
# Winnow.Web embeds the browser button, for its download.
COPY ui/extension/ ui/extension/
# Winnow.Core embeds these schemas as resources.
COPY specs/001-youtube-gist/contracts/gist-output.schema.json specs/001-youtube-gist/contracts/
COPY specs/003-owner-taste/contracts/verdict-output.schema.json specs/003-owner-taste/contracts/additions-output.schema.json specs/003-owner-taste/contracts/
COPY specs/005-gist-tags/contracts/tags-output.schema.json specs/005-gist-tags/contracts/
RUN dotnet publish src/Winnow.Web/Winnow.Web.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

# ---- runtime ---------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# yt-dlp reads captions; the version is pinned and logged at startup. Newer releases are adopted automatically once they are 3 days
# old: keep the ARG on one line, and see docs/releasing.md for how to undo one. Captions download without Deno (verified with yt-dlp
# 2026.10.26).
ARG YTDLP_VERSION=2026.12.12
ARG TARGETARCH
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl \
    && rm -rf /var/lib/apt/lists/* \
    && case "${TARGETARCH:-amd64}" in \
         amd64) asset=yt-dlp_linux ;; \
         arm64) asset=yt-dlp_linux_aarch64 ;; \
         *) echo "unsupported architecture ${TARGETARCH}" >&2; exit 1 ;; \
       esac \
    && base="https://github.com/yt-dlp/yt-dlp/releases/download/${YTDLP_VERSION}" \
    && curl -fsSL -o "/tmp/${asset}" "${base}/${asset}" \
    && curl -fsSL -o /tmp/SHA2-256SUMS "${base}/SHA2-256SUMS" \
    && (cd /tmp && grep " ${asset}\$" SHA2-256SUMS | sha256sum -c -) \
    && install -m 0755 "/tmp/${asset}" /usr/local/bin/yt-dlp \
    && rm -f "/tmp/${asset}" /tmp/SHA2-256SUMS

WORKDIR /app
COPY --from=build /app/publish .

# The data volume: the SQLite database, and the session key ring when no DataProtection:Key secret is set.
RUN mkdir /data && chown app:app /data
VOLUME /data

ENV ASPNETCORE_URLS=http://+:8080 \
    Winnow__DataDirectory=/data \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
USER app

# Shown at the end of the settings. scripts/build-image.sh gives the commit; the version comes later (scripts/ci/version/Dockerfile).
ARG WINNOW_COMMIT=
ENV WINNOW_COMMIT=${WINNOW_COMMIT}

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsS http://localhost:8080/healthz || exit 1

# Helper commands take the place of the server: `docker run --rm -it <image> hash-password` or `generate-key`.
ENTRYPOINT ["dotnet", "Winnow.Web.dll"]
