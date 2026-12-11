# 회의실·장비 예약 앱 이미지: Booking.Api 하나가 API와 Blazor WebAssembly 화면을 함께 내보낸다.

# 1) 빌드: 프로젝트 파일만 먼저 복사해 restore 결과를 캐시하고, 그다음 소스를 복사해 publish 한다.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json ./
COPY src/Booking.Api/Booking.Api.csproj src/Booking.Api/
COPY src/Booking.Client/Booking.Client.csproj src/Booking.Client/
COPY src/Booking.Shared/Booking.Shared.csproj src/Booking.Shared/
RUN dotnet restore src/Booking.Api/Booking.Api.csproj
COPY src/ src/
RUN dotnet publish src/Booking.Api/Booking.Api.csproj -c Release -o /app --no-restore

# 2) 실행: SDK 없이 ASP.NET Core 런타임만 담고, root가 아닌 기본 사용자(app)로 실행한다.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
LABEL org.opencontainers.image.source="https://github.com/Nick-ugi/csharp-room-booking"
LABEL org.opencontainers.image.description="회의실·장비 예약 (ASP.NET Core + Blazor WebAssembly)"
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Booking.Api.dll"]
