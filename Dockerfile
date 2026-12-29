FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

COPY src/EHealth.McpServer/EHealth.McpServer.csproj EHealth.McpServer/
RUN dotnet restore EHealth.McpServer/EHealth.McpServer.csproj -a $TARGETARCH

COPY src/EHealth.McpServer/ EHealth.McpServer/
RUN dotnet publish EHealth.McpServer/EHealth.McpServer.csproj \
    -c Release -o /out --no-restore -a $TARGETARCH

# The server speaks MCP over stdio: the agent runtime starts it for one review (docker run -i), or takes /app from
# this image into its own. The settings are given as arguments (--Review:PatientDid=...) or environment variables.
FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /out ./
ENTRYPOINT ["dotnet", "EHealth.McpServer.dll"]
