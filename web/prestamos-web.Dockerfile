# Contexto de construcción: web/
FROM node:24-alpine AS build
WORKDIR /app
COPY prestamos-web/package.json prestamos-web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY prestamos-web/ ./
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.29-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/prestamos-web/browser /usr/share/nginx/html
EXPOSE 8080
