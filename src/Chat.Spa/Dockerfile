FROM node:22-alpine AS build
WORKDIR /app

COPY src/Chat.Spa/package*.json ./
RUN npm ci

COPY src/Chat.Spa/ ./

# Static export (SPA-style) to ./out
RUN npm run build

FROM nginx:1.27-alpine AS runtime
COPY src/Chat.Spa/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/out/ /usr/share/nginx/html/
EXPOSE 80


