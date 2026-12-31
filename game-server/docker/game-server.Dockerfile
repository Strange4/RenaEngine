# AI contribution: No substantial AI-generated code
# Based on the c# ASP .NET Core dockerfile from learn.microsoft.com

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /game-server

# This runs on ubuntu noble
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
    protobuf-compiler=3.21.12-8.2build1 \
    libprotoc32t64=3.21.12-8.2build1 \
    nodejs=18.19.1+dfsg-6ubuntu5 \
    npm=9.2.0~ds1-2 \
    && rm -rf /var/lib/apt/lists/*

# typescript dependencies for building .zip
COPY Rena/generated/typescript/sdk-tools/package.json Rena/generated/typescript/sdk-tools/package-lock.json /sdk-tools/
RUN npm ci --prefix /sdk-tools

ARG GAME_NAME

# copy csproj and restore as distinct layers
COPY game-server.slnx .
COPY ${GAME_NAME}/*.csproj ./${GAME_NAME}/
COPY Rena/Rena.csproj ./Rena/
RUN dotnet restore ./${GAME_NAME} && dotnet restore ./Rena

# copy the files for the project
COPY ${GAME_NAME}/ ./${GAME_NAME}/
COPY Rena/ ./Rena/

WORKDIR /game-server/${GAME_NAME}

ARG RenaOptions__TSProtoPath="/sdk-tools/node_modules/ts-proto/protoc-gen-ts_proto"
ARG RenaOptions__GenerationDirectory

RUN dotnet publish -c release -o /app --no-restore \
    && dotnet /app/${GAME_NAME}.dll --generate

# final stage/image
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

ARG GAME_NAME
ARG RenaOptions__GenerationDirectory

COPY --from=build --chown=app /app /app/
COPY --from=build --chown=app /game-server/${GAME_NAME}/${RenaOptions__GenerationDirectory} /app/${RenaOptions__GenerationDirectory}/
COPY docker/entrypoint.sh ./entrypoint.sh
RUN mkdir -p /app/replays /app/container-logs && chown app /app/replays /app/container-logs
USER app
ENTRYPOINT ["./entrypoint.sh"]
