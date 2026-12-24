FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY JapaneseAI.Api/JapaneseAI.Api.csproj JapaneseAI.Api/
COPY JapaneseAI.BLL/JapaneseAI.BLL.csproj JapaneseAI.BLL/
COPY JapaneseAI.DAL/JapaneseAI.DAL.csproj JapaneseAI.DAL/

RUN dotnet restore JapaneseAI.Api/JapaneseAI.Api.csproj

COPY JapaneseAI.Api/ JapaneseAI.Api/
COPY JapaneseAI.BLL/ JapaneseAI.BLL/
COPY JapaneseAI.DAL/ JapaneseAI.DAL/

RUN dotnet publish JapaneseAI.Api/JapaneseAI.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS runtime
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

COPY --from=build /app/publish .

USER $APP_UID
ENTRYPOINT ["dotnet", "JapaneseAI.Api.dll"]