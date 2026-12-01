import { INTL_LOCALES, LOCALES, type Locale } from "@/lib/i18n/config";

// Форматы на каждый язык создаются один раз. Язык всюду обязателен: забытый найдёт проверка типов.
const perLocale = <T>(create: (intlLocale: string) => T) =>
  Object.fromEntries(LOCALES.map((locale) => [locale, create(INTL_LOCALES[locale])])) as Record<Locale, T>;

// Даты — в UTC: сервер и браузер должны отрендерить одинаковую строку, иначе React увидит расхождение при гидратации.
const dateFormats = perLocale((locale) => new Intl.DateTimeFormat(locale, { dateStyle: "long", timeZone: "UTC" }));

export const formatDate = (value: string, locale: Locale) =>
  dateFormats[locale].format(new Date(value));

// Оценки по шкале 1–10, средние — с одним знаком после запятой.
const scoreFormats = perLocale((locale) => new Intl.NumberFormat(locale, { minimumFractionDigits: 1, maximumFractionDigits: 1 }));

export const formatScore = (value: number, locale: Locale) =>
  scoreFormats[locale].format(value);

const percentFormats = perLocale((locale) => new Intl.NumberFormat(locale, { style: "percent", maximumFractionDigits: 0 }));

// Процент от 0 до 100 — как «80 %» (по-английски «80%»). Так показываются оценки по критериям.
export const formatPercent = (value: number, locale: Locale) =>
  percentFormats[locale].format(value / 100);

const STATUS_LABELS: Record<Locale, Record<string, string>> = {
  ru: { Pending: "На модерации", Published: "Опубликован", Rejected: "Отклонён" },
  en: { Pending: "In moderation", Published: "Published", Rejected: "Rejected" },
};

export const reviewStatusLabel = (status: string | null, locale: Locale) =>
  (status && STATUS_LABELS[locale][status]) ?? status ?? "";

// Заявки на нового обзорщика и привязку профиля.
const REQUEST_STATUS_LABELS: Record<Locale, Record<string, string>> = {
  ru: { Pending: "На рассмотрении", Approved: "Одобрена", Rejected: "Отклонена" },
  en: { Pending: "Under review", Approved: "Approved", Rejected: "Rejected" },
};

export const requestStatusLabel = (status: string | null, locale: Locale) =>
  (status && REQUEST_STATUS_LABELS[locale][status]) ?? status ?? "";

const FORMAT_LABELS: Record<Locale, Record<string, string>> = {
  ru: { Article: "Статья", Video: "Видео", Stream: "Стрим", Podcast: "Подкаст" },
  en: { Article: "Article", Video: "Video", Stream: "Stream", Podcast: "Podcast" },
};

export const materialFormatLabel = (format: string, locale: Locale) =>
  FORMAT_LABELS[locale][format] ?? format;

const ROLE_LABELS: Record<Locale, Record<string, string>> = {
  ru: { Admin: "Администратор", Moderator: "Модератор" },
  en: { Admin: "Administrator", Moderator: "Moderator" },
};

export const roleLabel = (role: string, locale: Locale) =>
  ROLE_LABELS[locale][role] ?? role;
