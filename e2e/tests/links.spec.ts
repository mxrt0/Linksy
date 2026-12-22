import { expect, test } from "@playwright/test";
import { randomBytes } from "node:crypto";
import { baseURL } from "../playwright.config";
import { createLink, signUp } from "./helpers";

// Links point at the app's own health check, so the tests need no outside network.
const destination = `${baseURL}/api/health`;
const alias = (prefix: string) => `${prefix}-${randomBytes(4).toString("hex")}`;

test("a short link redirects, and the click shows up in analytics", async ({ page, browser }) => {
  await signUp(page);
  const code = alias("hc");
  await createLink(page, destination, code);

  const visitorContext = await browser.newContext();
  const visitor = await visitorContext.newPage();
  await visitor.goto(`/r/${code}`);
  await expect(visitor).toHaveURL(destination);
  await visitorContext.close();

  // Clicks are saved by a background writer, so allow it a moment.
  await expect
    .poll(async () => {
      const links = (await (await page.request.get("/api/links")).json()) as { shortCode: string; clicks: number }[];
      return links.find((l) => l.shortCode === code)?.clicks;
    }, { timeout: 15_000 })
    .toBe(1);

  await page.goto(`/analytics/${code}`);
  await expect(page.getByText(/^1 unique visitors?$/)).toBeVisible();
});

test("a password-protected link asks visitors for the password", async ({ page, browser }) => {
  await signUp(page);
  const code = alias("locked");
  await createLink(page, destination, code, "open-sesame");

  const visitorContext = await browser.newContext();
  const visitor = await visitorContext.newPage();
  await visitor.goto(`/r/${code}`);
  await expect(visitor).toHaveURL(new RegExp(`/r/${code}/auth$`));

  const field = visitor.getByLabel("Enter password to continue");
  await expect(field).toBeFocused();
  await field.fill("wrong");
  await field.press("Enter");
  await expect(visitor.getByText("Invalid password.")).toBeVisible();

  await field.fill("open-sesame");
  await field.press("Enter");
  await expect(visitor).toHaveURL(destination);
  await visitorContext.close();
});
