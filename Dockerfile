# ════════════════════════════════════════════════════════════
# Stage 1 — Build
# ════════════════════════════════════════════════════════════
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore (cache layer — kod o'zgarsa ham paketi qayta yuklamaydi)
COPY SmartCity.Api.csproj ./
RUN dotnet restore

# Build + Publish
COPY . ./
RUN dotnet publish -c Release -o /app/publish --no-restore

# ════════════════════════════════════════════════════════════
# Stage 2 — Runtime
# ════════════════════════════════════════════════════════════
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# ── Playwright Chromium uchun Linux kutubxonalar ─────────────
RUN apt-get update && apt-get install -y --no-install-recommends \
    wget curl ca-certificates \
    # Chromium core
    libglib2.0-0 libnss3 libnspr4 \
    libatk1.0-0 libatk-bridge2.0-0 libcups2 \
    libdrm2 libxkbcommon0 libxcomposite1 libxdamage1 \
    libxfixes3 libxrandr2 libgbm1 libasound2 \
    libx11-6 libx11-xcb1 libxcb1 libxext6 \
    libpango-1.0-0 libcairo2 libgdk-pixbuf-2.0-0 \
    fonts-liberation \
    # .NET tools uchun
    dotnet-sdk-8.0 \
    && rm -rf /var/lib/apt/lists/*

# ── Published fayllarni nusxalash ────────────────────────────
COPY --from=build /app/publish ./

# ── Playwright Chromium o'rnatish ─────────────────────────────
# Playwright NuGet paketi publish vaqtida playwright.sh ni chiqaradi
RUN chmod +x ./playwright.sh 2>/dev/null || true
RUN PLAYWRIGHT_BROWSERS_PATH=/root/.cache/ms-playwright \
    dotnet tool install --global Microsoft.Playwright.CLI --version 1.44.0 2>/dev/null | true
ENV PATH="$PATH:/root/.dotnet/tools"
RUN PLAYWRIGHT_BROWSERS_PATH=/root/.cache/ms-playwright \
    playwright install chromium 2>/dev/null || \
    PLAYWRIGHT_BROWSERS_PATH=/root/.cache/ms-playwright \
    pwsh ./playwright.ps1 install chromium 2>/dev/null || \
    echo "[WARN] Playwright Chromium o'rnatilmadi — Edge kerak bo'lsa VPS da alohida o'rnating"

ENV PLAYWRIGHT_BROWSERS_PATH=/root/.cache/ms-playwright

# ── ASP.NET sozlamalar ────────────────────────────────────────
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "SmartCity.Api.dll"]
