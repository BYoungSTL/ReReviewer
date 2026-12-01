import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Сборка с минимальным набором node_modules для Docker (см. Dockerfile).
  output: "standalone",
  cacheComponents: true,
  partialPrefetching: true,
  experimental: {
    // Страница 404 для адресов, которых нет: корневой layout внутри [lang], и обычный not-found.tsx её не покрывает.
    globalNotFound: true,
  },
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
