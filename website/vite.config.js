import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// base './' works both at kevin99872.github.io/EZmcp-Server/ and on a custom subdomain.
export default defineConfig({ base: './', plugins: [react()] })
