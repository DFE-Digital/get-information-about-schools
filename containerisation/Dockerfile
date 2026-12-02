# escape=`

# The CI pipeline builds the application and puts only the filesystem-published
# site under containerisation/publish before building this image.
FROM mcr.microsoft.com/windows/servercore:ltsc2022 AS published-site
SHELL ["powershell", "-NoLogo", "-ExecutionPolicy", "Bypass", "-Command", "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue';"]
WORKDIR C:\site
COPY publish/ C:/site/
RUN if (-not (Test-Path C:\site\Web.config)) { throw 'publish/ must contain the published Web.config at its root.' }

FROM mcr.microsoft.com/dotnet/framework/aspnet:4.8.1-windowsservercore-ltsc2022 AS runtime
SHELL ["powershell", "-NoLogo", "-ExecutionPolicy", "Bypass", "-Command", "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue';"]
WORKDIR C:\inetpub\wwwroot
COPY --from=published-site C:/site/ C:/inetpub/wwwroot/

# Bulk-upload code uses Path.GetTempPath(). Keep temporary writes out of the
# application directory and grant IIS workers access only to this directory.
RUN New-Item -ItemType Directory -Force C:\Temp | Out-Null; `
    icacls C:\Temp /grant "IIS_IUSRS:(OI)(CI)M" /T | Out-Null
ENV TEMP=C:\Temp
ENV TMP=C:\Temp

EXPOSE 80

# Add /health/live in the application and exempt it from app-level auth first.
HEALTHCHECK --interval=30s --timeout=10s --start-period=120s --retries=3 CMD ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", "try { $response = Invoke-WebRequest -UseBasicParsing -Uri 'http://localhost/health/live' -TimeoutSec 5; if ($response.StatusCode -ne 200) { exit 1 } } catch { exit 1 }"]
