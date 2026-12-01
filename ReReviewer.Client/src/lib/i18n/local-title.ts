import type { Locale } from "./config";

// Название знака или критерия из базы на языке посетителя. Русское есть всегда, английское — если его заполнили:
// без перевода на английском сайте остаётся русское.
export const localTitle = (title: string | null, titleEn: string | null, locale: Locale) =>
  (locale === "en" && titleEn) || title || "";
