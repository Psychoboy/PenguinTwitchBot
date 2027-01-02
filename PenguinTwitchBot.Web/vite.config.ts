import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import path from 'node:path';

const backendTarget = process.env.PTB_BACKEND_URL || 'https://localhost:8080';

export default defineConfig(({ command }) => ({
  plugins: [react()],
  base: command === 'build' ? '/app/' : '/',
  build: {
    outDir: path.resolve(import.meta.dirname, '../PenguinTwitchBot/wwwroot/app'),
    emptyOutDir: true,
    sourcemap: false,
    rollupOptions: {
      input: {
        main: path.resolve(import.meta.dirname, 'index.html'),
        setup: path.resolve(import.meta.dirname, 'setup.html'),
      },
      output: {
        manualChunks(id) {
          if (id.includes('node_modules/@microsoft/signalr')) return 'signalr-vendor';
          if (id.includes('node_modules/@tanstack/')) return 'query-vendor';
          if (
            id.includes('node_modules/react/') ||
            id.includes('node_modules/react-dom/') ||
            id.includes('node_modules/react-router')
          ) {
            return 'react-vendor';
          }
          return undefined;
        },
      },
    },
  },
  server: {
    port: 5173,
    strictPort: true,
    // Tests compare the overlay scripts with the editor's settings.
    fs: { allow: ['.', '../PenguinTwitchBot/wwwroot/js'] },
    proxy: {
      '/api': { target: backendTarget, changeOrigin: true, secure: false },
      '/media': { target: backendTarget, changeOrigin: true, secure: false },
      '/mainhub': { target: backendTarget, changeOrigin: true, secure: false, ws: true },
      '/ythub': { target: backendTarget, changeOrigin: true, secure: false, ws: true },
      '/ws': { target: backendTarget, changeOrigin: true, secure: false, ws: true },
      '/signin': { target: backendTarget, changeOrigin: true, secure: false },
      '/signout': { target: backendTarget, changeOrigin: true, secure: false },
    },
  },
  test: {
    globals: true,
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
}));
