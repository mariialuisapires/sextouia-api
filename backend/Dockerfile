# Imagem da API do SextouIA para o Render (ou qualquer host de container).
# Build a partir da pasta backend/:  docker build -t sextouia-api .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaura primeiro (camada em cache enquanto os .csproj não mudarem).
COPY SextouIA.slnx ./
COPY src/SextouIA.Domain/SextouIA.Domain.csproj src/SextouIA.Domain/
COPY src/SextouIA.Application/SextouIA.Application.csproj src/SextouIA.Application/
COPY src/SextouIA.Infrastructure/SextouIA.Infrastructure.csproj src/SextouIA.Infrastructure/
COPY src/SextouIA.API/SextouIA.API.csproj src/SextouIA.API/
RUN dotnet restore src/SextouIA.API/SextouIA.API.csproj

COPY src/ src/
RUN dotnet publish src/SextouIA.API/SextouIA.API.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# Dados de fuso horário: "hoje" e a semana usam America/Sao_Paulo (App:TimeZone).
RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_ENVIRONMENT=Production
# O Render informa a porta em PORT (o Program.cs usa); 8080 é o padrão fora do Render.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "SextouIA.API.dll"]
