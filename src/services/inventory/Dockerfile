ARG DOTNET_SDK_IMAGE
ARG DOTNET_ASPNET_IMAGE

FROM ${DOTNET_SDK_IMAGE} AS build
WORKDIR /repo/src/services/inventory
COPY --from=packages . /repo/artifacts/packages
COPY nuget.config Directory.Build.props Directory.Packages.props ./
COPY Inventory.Api/Inventory.Api.csproj Inventory.Api/
COPY Inventory.Contracts/Inventory.Contracts.csproj Inventory.Contracts/
RUN dotnet restore Inventory.Api/Inventory.Api.csproj -p:Configuration=Release
COPY Inventory.Api/ Inventory.Api/
COPY Inventory.Contracts/ Inventory.Contracts/
RUN dotnet publish Inventory.Api/Inventory.Api.csproj -c Release --no-restore -o /app -p:MinVerSkip=true

FROM ${DOTNET_ASPNET_IMAGE} AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Inventory.Api.dll"]
