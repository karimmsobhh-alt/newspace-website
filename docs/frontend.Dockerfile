# Build from the repository root: docker build -f docs/frontend.Dockerfile .
# This builds Angular only, not the root static seed snapshot generator.
FROM node:22.23-bookworm-slim AS build
WORKDIR /src/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
COPY content/seed.json ./public/seed.json
ARG BASE_HREF=/
ARG API_URL=
ARG SITE_URL=
ARG TURNSTILE_SITE_KEY=
# Public values only. No passwords, bearer tokens, or database credentials here.
RUN API_URL="$API_URL" SITE_URL="$SITE_URL" TURNSTILE_SITE_KEY="$TURNSTILE_SITE_KEY" node -e 'const fs=require("node:fs"); const api=process.env.API_URL||""; if(api){const u=new URL(api); if(!["https:","http:"].includes(u.protocol)||u.username||u.password||u.pathname!=="/"||u.search||u.hash) throw new Error("API_URL must be an HTTP(S) origin, without /api or credentials");} fs.writeFileSync("public/config.json",JSON.stringify({apiUrl:api.replace(/\/$/,""),siteUrl:process.env.SITE_URL||"",turnstileSiteKey:process.env.TURNSTILE_SITE_KEY||""})+"\n");'
RUN npm run build -- --base-href "$BASE_HREF"

FROM nginx:stable-alpine AS runtime
COPY docs/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/frontend/dist/portal/browser/ /usr/share/nginx/html/
EXPOSE 80
