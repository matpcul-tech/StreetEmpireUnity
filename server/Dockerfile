# Linux dedicated server image for Edgegap.
# Build context is a copy of this folder plus build/StandaloneLinux64 (the Build Linux Server output).
# The image does not contain API tokens.
FROM ubuntu:22.04

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates libgcc-s1 libstdc++6 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /server

COPY build/StandaloneLinux64/ /server/
COPY server/entrypoint.sh /server/entrypoint.sh

RUN chmod +x /server/entrypoint.sh \
    && find /server -type f -name "*.x86_64" -exec chmod +x {} \;

EXPOSE 7777/udp

ENV PORT=7777
ENV MAX_PLAYERS=8

ENTRYPOINT ["/server/entrypoint.sh"]
