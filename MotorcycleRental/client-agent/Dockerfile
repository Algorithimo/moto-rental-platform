# Sandbox of the client agent: an exploratory tester that plays a customer of the API.
# The build context is this folder only, so the source code of the project is not in the image.
# No credential is written here: the model credential arrives as an environment variable when the container runs.

FROM node:22-slim

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl jq \
    && rm -rf /var/lib/apt/lists/*

# The agent is the Claude Code CLI, run without a terminal (claude -p).
ARG CLAUDE_CODE_VERSION=latest
RUN npm install --global "@anthropic-ai/claude-code@${CLAUDE_CODE_VERSION}" && npm cache clean --force

# A user without privileges, a folder to work in and the one folder where the report is written.
RUN useradd --create-home --uid 1700 tester \
    && mkdir /work /report \
    && chown tester /work /report

COPY charter.md entrypoint.sh /opt/client-agent/
RUN chmod 0555 /opt/client-agent/entrypoint.sh

# The CLI checks certificates against its own list and refused the chain of the model provider seen from this
# container (the root arrives cross-signed), while curl, openssl and Node accepted it. Point it to the
# certificate store of the system, the same one curl uses.
ENV NODE_EXTRA_CA_CERTS=/etc/ssl/certs/ca-certificates.crt

USER tester
WORKDIR /work
ENTRYPOINT ["/opt/client-agent/entrypoint.sh"]
