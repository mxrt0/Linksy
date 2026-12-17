import { defineConfig } from 'vitest/config'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  test: {
    environment: 'jsdom',
    env: { VITE_API_URL: '' },
    include: ['src/**/*.test.ts', 'src/**/*.test.tsx'],
  },
})
