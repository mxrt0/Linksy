import { expect, type Page } from "@playwright/test";
import { randomBytes } from "node:crypto";
import { readdir, readFile } from "node:fs/promises";
import path from "node:path";
import { emailDir } from "../playwright.config";

export interface TestUser {
  username: string;
  email: string;
  password: string;
}

export function newUser(): TestUser {
  const id = randomBytes(5).toString("hex");
  return { username: `e2e_${id}`, email: `e2e-${id}@example.test`, password: `E2e-${id}-Passw0rd!` };
}

export async function signUp(page: Page, user: TestUser = newUser()): Promise<TestUser> {
  await page.goto("/register");
  await page.getByLabel("Username").fill(user.username);
  await page.getByLabel("Email").fill(user.email);
  await page.getByLabel("Password", { exact: true }).fill(user.password);
  await page.getByLabel("Confirm password").fill(user.password);
  await page.locator("form").getByRole("button", { name: "Create account" }).click();
  await expect(page).toHaveURL(/\/dashboard$/);
  return user;
}

export async function signIn(page: Page, email: string, password: string) {
  await page.goto("/login");
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password", { exact: true }).fill(password);
  await page.locator("form").getByRole("button", { name: "Sign in" }).click();
}

interface StoredEmail {
  to: string;
  subject: string;
  html: string;
  text: string;
}

/** Names of the emails already in the pickup folder, so a later wait only accepts newer ones. */
export async function emailsSoFar(): Promise<Set<string>> {
  return new Set((await readdir(emailDir).catch(() => [] as string[])).filter((f) => f.endsWith(".json")));
}

/** Waits for an email to an address whose subject matches, from the API's pickup folder. */
export async function waitForEmail(to: string, subject: RegExp, ignore: Set<string> = new Set()): Promise<StoredEmail> {
  const deadline = Date.now() + 15_000;

  while (Date.now() < deadline) {
    const files = (await readdir(emailDir).catch(() => [] as string[]))
      .filter((f) => f.endsWith(".json") && !ignore.has(f))
      .sort()
      .reverse();

    for (const file of files) {
      const message = JSON.parse(await readFile(path.join(emailDir, file), "utf8")) as StoredEmail;
      if (message.to === to && subject.test(message.subject)) return message;
    }

    await new Promise((r) => setTimeout(r, 200));
  }

  throw new Error(`No email to ${to} matching ${subject}`);
}

/** The link in an email, made relative so it opens on the test server. */
export function linkIn(message: StoredEmail): string {
  const match = message.text.match(/https?:\/\/\S+?(\/(?:reset-password|confirm-email)\?uid=\S+&token=[\w-]+)/);
  if (!match) throw new Error("No link in the email");
  return match[1];
}

export async function createLink(page: Page, url: string, alias: string, linkPassword?: string) {
  await page.goto("/links/new");
  await page.getByPlaceholder("https://example.com/very/long/url").fill(url);
  const aliasInput = page.getByPlaceholder("your-link");
  await aliasInput.fill(alias);
  await expect(page.getByText("✓")).toBeVisible();

  if (linkPassword) {
    await page.getByText("Protect with password").click();
    await page.getByPlaceholder("Enter password").fill(linkPassword);
  }

  await page.getByRole("button", { name: "Create link" }).click();
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByText(`/r/${alias}`).first()).toBeVisible();
}
