"use server";

import { cookies } from "next/headers";
import { isLocale, LOCALE_COOKIE, LOCALE_COOKIE_OPTIONS } from "./config";

// Смена языка. Страницу на новом языке загружает переключатель (components/language-switch.tsx): следующий запрос
// proxy.ts по этой cookie перепишет на новый язык.
export async function setLocale(locale: string) {
  if (!isLocale(locale)) return;

  (await cookies()).set(LOCALE_COOKIE, locale, LOCALE_COOKIE_OPTIONS);
}
