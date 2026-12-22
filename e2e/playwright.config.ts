import { defineConfig, devices } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const port = Number(process.env.E2E_PORT ?? 5199);
export const baseURL = `http://localhost:${port}`;
export const emailDir = path.join(here, ".emails");

// LocalDB on Windows; CI passes a SQL Server container's connection string.
const connectionString =
  process.env.E2E_CONNECTION_STRING ??
  "Server=(localdb)\\MSSQLLocalDB;Database=LinksyE2E;Trusted_Connection=True;Encrypt=false;";

export default defineConfig({
  testDir: "./tests",
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  workers: process.env.CI ? 2 : undefined,
  reporter: process.env.CI ? [["github"], ["html", { open: "never" }]] : [["list"], ["html", { open: "never" }]],
  use: {
    baseURL,
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
  webServer: {
    // The API serves the client built by `npm run e2e` (client/dist-e2e), like the deployed app.
    command: "dotnet run --project ../server/src/Linksy.Api --configuration Release --no-launch-profile",
    url: `${baseURL}/api/health`,
    timeout: 180_000,
    reuseExistingServer: !process.env.CI,
    stdout: "pipe",
    stderr: "pipe",
    env: {
      ASPNETCORE_ENVIRONMENT: "Production",
      ASPNETCORE_URLS: baseURL,
      ASPNETCORE_WEBROOT: path.resolve(here, "../client/dist-e2e"),
      ConnectionStrings__DefaultConnection: connectionString,
      App__PublicUrl: baseURL,
      Jwt__Key: "e2e-tests-only-signing-key-0123456789abcdef-0123456789",
      Email__PickupDirectory: emailDir,
      // Every test runs from one address, so lift the per-client limits.
      RateLimiting__Auth: "1000",
      RateLimiting__Write: "1000",
      RateLimiting__Standard: "5000",
      // Keep the log readable: SQL statements would bury any real error.
      "Logging__LogLevel__Microsoft.EntityFrameworkCore": "Warning",
    },
  },
});
