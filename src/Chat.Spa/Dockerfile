FROM node:22-alpine AS build
WORKDIR /app

COPY src/Chat.Spa/package*.json ./
RUN npm ci

COPY src/Chat.Spa/ ./

RUN npm run build

FROM node:22-alpine AS runtime
WORKDIR /app
ENV NODE_ENV=production

COPY src/Chat.Spa/package*.json ./
RUN npm ci --omit=dev

COPY --from=build /app/.next/ ./.next/
COPY --from=build /app/public/ ./public/
COPY --from=build /app/next.config.ts ./next.config.ts

EXPOSE 3000
CMD ["npm","run","start","--","-p","3000"]


