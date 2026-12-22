import { expect, test } from "@playwright/test";
import { emailsSoFar, linkIn, signIn, signUp, waitForEmail } from "./helpers";

test("a new account confirms its email from the link it is sent", async ({ page }) => {
  const user = await signUp(page);

  await page.goto("/settings");
  await expect(page.getByText("Unconfirmed", { exact: true })).toBeVisible();

  const email = await waitForEmail(user.email, /confirm/i);
  await page.goto(linkIn(email));
  await expect(page.getByRole("heading", { name: "Email confirmed" })).toBeVisible();

  await page.goto("/settings");
  await expect(page.getByText("Confirmed", { exact: true })).toBeVisible();
});

test("resetting a forgotten password works once and signs out other sessions", async ({ page, browser }) => {
  const user = await signUp(page);
  const before = await emailsSoFar();

  const other = await browser.newContext();
  const visitor = await other.newPage();
  await visitor.goto("/login");
  await visitor.getByRole("link", { name: "Forgot password?" }).click();
  // Wait for the new page, or the email could land in the sign-in form as it unmounts.
  await expect(visitor.getByRole("heading", { name: "Reset your password" })).toBeVisible();
  await visitor.getByLabel("Email").fill(user.email);
  await visitor.getByRole("button", { name: "Send reset link" }).click();
  await expect(visitor.getByRole("heading", { name: "Check your inbox" })).toBeVisible();

  const link = linkIn(await waitForEmail(user.email, /reset/i, before));
  const newPassword = `${user.password}-new`;
  await visitor.goto(link);
  await visitor.getByLabel("New password", { exact: true }).fill(newPassword);
  await visitor.getByLabel("Confirm new password").fill(newPassword);
  await visitor.getByRole("button", { name: "Set new password" }).click();
  await expect(visitor).toHaveURL(/\/login$/);
  await expect(visitor.getByText("Password changed")).toBeVisible();

  // The browser that was signed in before the reset is signed out.
  await page.goto("/dashboard");
  await expect(page).toHaveURL(/\/login$/);

  await signIn(visitor, user.email, user.password);
  await expect(visitor.getByText("Invalid email or password.")).toBeVisible();

  await signIn(visitor, user.email, newPassword);
  await expect(visitor).toHaveURL(/\/dashboard$/);

  // A reset link works only once.
  await visitor.goto(link);
  await visitor.getByLabel("New password", { exact: true }).fill(`${newPassword}-again`);
  await visitor.getByLabel("Confirm new password").fill(`${newPassword}-again`);
  await visitor.getByRole("button", { name: "Set new password" }).click();
  await expect(visitor.getByText(/invalid or has expired/i)).toBeVisible();

  await other.close();
});
