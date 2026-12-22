import { expect, test } from "@playwright/test";
import { randomBytes } from "node:crypto";
import { baseURL } from "../playwright.config";
import { createLink, signUp } from "./helpers";

test("deleting the account signs out and takes its links down", async ({ page }) => {
  const user = await signUp(page);
  const code = `bye-${randomBytes(4).toString("hex")}`;
  await createLink(page, `${baseURL}/api/health`, code);

  await page.goto("/settings");
  await page.getByRole("button", { name: "Delete account" }).click();
  const dialog = page.getByRole("dialog", { name: "Delete your account?" });
  await dialog.getByLabel("Confirm with your password").fill(user.password);
  await dialog.getByLabel("Confirm with your password").press("Enter");

  await expect(page).toHaveURL(`${baseURL}/`);
  await expect(page.getByText("Your account has been deleted")).toBeVisible();

  await page.goto(`/r/${code}`);
  await expect(page).toHaveURL(/\/not-found$/);
});

test.describe("on a phone", () => {
  test.use({ viewport: { width: 375, height: 812 }, isMobile: true, hasTouch: true });

  test("the dashboard fits the screen and the menu holds the navigation", async ({ page }) => {
    await signUp(page);
    await createLink(page, `${baseURL}/api/health`, `phone-${randomBytes(4).toString("hex")}`);

    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
    expect(overflow).toBeLessThanOrEqual(1);

    await page.getByRole("button", { name: "Account menu" }).click();
    await page.getByRole("button", { name: "Analytics" }).click();
    await expect(page).toHaveURL(/\/analytics/);
  });
});
