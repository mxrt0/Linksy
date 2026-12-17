# Linksy client

The React 19 + TypeScript single-page app for [Linksy](../README.md), built with Vite and Tailwind CSS.

```powershell
Copy-Item .env.example .env
npm ci
npm run dev
```

| Script | Purpose |
| --- | --- |
| `npm run dev` | Dev server on <http://localhost:5173> |
| `npm run build` | Type-check and build to `dist/` |
| `npm test` | Run the Vitest suite once |
| `npm run test:watch` | Re-run tests on change |
| `npm run lint` | ESLint |

`VITE_API_URL` is the address of the API. Leave it empty when the API serves the built app from the same origin, as it does in production.

The full setup, including the API, is in the [root README](../README.md#run-it-locally).
