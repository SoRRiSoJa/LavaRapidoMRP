# Imagem única para API e Web: docker build --build-arg PROJETO=LavaRapidoMRP.API .
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG PROJETO
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY LavaRapidoMRP.Domain/*.csproj LavaRapidoMRP.Domain/
COPY LavaRapidoMRP.Application/*.csproj LavaRapidoMRP.Application/
COPY LavaRapidoMRP.Infrastructure/*.csproj LavaRapidoMRP.Infrastructure/
COPY LavaRapidoMRP.API/*.csproj LavaRapidoMRP.API/
COPY LavaRapidoMRP.Web/*.csproj LavaRapidoMRP.Web/
RUN dotnet restore ${PROJETO}/${PROJETO}.csproj
COPY Sql/ Sql/
COPY LavaRapidoMRP.Domain/ LavaRapidoMRP.Domain/
COPY LavaRapidoMRP.Application/ LavaRapidoMRP.Application/
COPY LavaRapidoMRP.Infrastructure/ LavaRapidoMRP.Infrastructure/
COPY LavaRapidoMRP.API/ LavaRapidoMRP.API/
COPY LavaRapidoMRP.Web/ LavaRapidoMRP.Web/
RUN dotnet publish ${PROJETO}/${PROJETO}.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
ARG PROJETO
ENV PROJETO=${PROJETO} ASPNETCORE_HTTP_PORTS=8080
WORKDIR /app
COPY --from=build /app .
# O volume das chaves de sessão do Web nasce com o dono certo.
RUN mkdir -p /chaves && chown $APP_UID /chaves
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet $PROJETO.dll"]
