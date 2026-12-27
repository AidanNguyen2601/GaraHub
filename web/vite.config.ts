import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  server: { port: 5220, proxy: { '/api': 'http://localhost:8220' } },
  build: { chunkSizeWarningLimit: 1600 },
})
