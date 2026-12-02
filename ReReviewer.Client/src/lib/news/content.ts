import type { Locale } from "@/lib/i18n/config";

// Как показывать новость: язык, абзацы, отрывок для списка и метатегов, адрес обложки.

// Русский текст есть всегда, английский — если его перевели (заголовок и текст вместе). Без перевода на английском
// сайте остаётся русская новость, и lang подсказывает это программам чтения с экрана.
export function localNews(article: { title: string; titleEn: string | null; text: string; textEn: string | null }, locale: Locale) {
  const translated = locale === "en" && article.titleEn !== null && article.textEn !== null;

  return translated
    ? { title: article.titleEn!, text: article.textEn!, lang: "en" as const }
    : { title: article.title, text: article.text, lang: "ru" as const };
}

// Абзацы разделены пустой строкой; одиночный перевод строки остаётся внутри абзаца.
export const paragraphs = (text: string) =>
  text.split(/\n\s*\n/).map((paragraph) => paragraph.trim()).filter(Boolean);

// Начало первого абзаца, не длиннее max символов и не обрываясь на середине слова.
export function excerpt(text: string, max: number) {
  const first = (paragraphs(text)[0] ?? "").replace(/\s+/g, " ");
  if (first.length <= max) return first;

  const cut = first.slice(0, max - 1);
  const space = cut.lastIndexOf(" ");

  return `${(space > max / 2 ? cut.slice(0, space) : cut).replace(/[\s.,;:!?—-]+$/, "")}…`;
}

// Обложка через BFF-прокси этого сайта. Версия (время загрузки) меняет адрес при каждой новой картинке,
// поэтому браузер может кэшировать её надолго. Без версии обложки нет — null.
export const newsCoverUrl = (id: string, version: string | null | undefined) =>
  version ? `/api/news/${id}/cover?v=${encodeURIComponent(version)}` : null;
