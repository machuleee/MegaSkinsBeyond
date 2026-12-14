FROM mcr.microsoft.com/dotnet/sdk:9.0@sha256:3fcf6f1e809c0553f9feb222369f58749af314af6f063f389cbd2f913b4ad556 AS build
WORKDIR /App

# Restore first, from the project file alone, so this layer is reused until the dependencies change.
# The project is named explicitly because the repo also holds a solution and a test project.
COPY MegaSkins.csproj ./
RUN dotnet restore MegaSkins.csproj
# Then copy the source and publish a release
COPY . ./
RUN dotnet publish MegaSkins.csproj -c Release --no-restore -o out

# Build runtime image
FROM mcr.microsoft.com/dotnet/aspnet:9.0@sha256:b4bea3a52a0a77317fa93c5bbdb076623f81e3e2f201078d89914da71318b5d8
WORKDIR /App
COPY --from=build /App/out .
# The app only reads its own files and listens on 8080 (unprivileged), so it doesn't need root.
# APP_UID (1654) is the non-root "app" user that ships with Microsoft's .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "MegaSkins.dll"]