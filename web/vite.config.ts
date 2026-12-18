/// <reference types="vitest" />
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import path from "path";
import { readFileSync } from "fs";

const pkg = JSON.parse(
  readFileSync(path.resolve(import.meta.dirname, "package.json"), "utf-8"),
) as {
  version: string;
};
// Release builds set APP_VERSION (see build/build.ps1); dev/preview falls back to package.json.
const appVersion = process.env.APP_VERSION ?? pkg.version;

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      "@": path.resolve(import.meta.dirname, "src"),
    },
  },
  define: {
    __APP_VERSION__: JSON.stringify(appVersion),
  },
  server: {
    port: 5173,
    // "/api" is the mount point the SPA addresses the API through. The proxy
    // forwards it as it is, and the API's development-only UsePathBase("/api")
    // strips it there: the same job IIS does as the PathBase of the child
    // application. Stripping it here instead would leave the API with no
    // PathBase, so Swagger and Location headers would name paths without /api.
    proxy: {
      "/api": "http://localhost:5135",
    },
  },
  build: {
    chunkSizeWarningLimit: 1500,
  },
  test: {
    globals: true,
    environment: "jsdom",
    setupFiles: ["./src/test/setup.ts"],
    css: false,
  },
});
