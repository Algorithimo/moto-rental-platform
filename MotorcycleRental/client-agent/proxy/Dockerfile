# The only way out of the sandbox network: a forward proxy that refuses every host not on its list.
FROM alpine:3.22
RUN apk add --no-cache tinyproxy
COPY tinyproxy.conf allowed-hosts /etc/tinyproxy/
USER tinyproxy
EXPOSE 8888
ENTRYPOINT ["tinyproxy", "-d", "-c", "/etc/tinyproxy/tinyproxy.conf"]
