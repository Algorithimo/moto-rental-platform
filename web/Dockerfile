# The front end (#31): Node builds the files and nginx, with no root user, serves them.
FROM node:24.24.0-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginx/nginx-unprivileged:1.30.9-alpine
COPY --from=build /web/dist/web/browser /usr/share/nginx/html
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
