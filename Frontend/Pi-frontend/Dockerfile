# Build stage
FROM node:20-alpine AS build
WORKDIR /app

COPY package*.json ./
RUN npm ci

COPY . .
RUN npm run build -- --configuration production

# Runtime stage com Nginx
FROM nginx:alpine AS final
WORKDIR /usr/share/nginx/html

# Limpar arquivos default do nginx
RUN rm -rf ./*

# Copiar build da aplicacao Angular
COPY --from=build /app/dist/Pi-frontend/browser .

# Copiar configuracao personalizada do Nginx (suporte a SPA routing e proxy)
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]
