import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

// `npm run dev` serves the interface and passes everything that the app answers itself on to a running Winnow.
const app = process.env['WINNOW_URL'] ?? 'http://localhost:5000'
const answeredByTheApp = [
    '/api',
    '/add',
    '/login',
    '/logout',
    '/signed-out',
    '/signin-oidc',
    '/access-denied',
    '/auth-error',
]

export default defineConfig({
    plugins: [vue()],
    build: {
        outDir: '../src/Winnow.Web/wwwroot',
        emptyOutDir: true,
        // One script file, so that a page that stays open never asks for a part that a newer version no longer has (research R12).
        rolldownOptions: { output: { codeSplitting: false } },
        // The policy allows no data: addresses (research R14).
        assetsInlineLimit: 0,
        modulePreload: { polyfill: false },
        license: { fileName: 'licenses.txt' },
    },
    server: { proxy: Object.fromEntries(answeredByTheApp.map((path) => [path, app])) },
    // Vitest makes style sheets empty otherwise, also for a test that reads one.
    test: { include: ['tests/**/*.test.ts'], css: true },
})
