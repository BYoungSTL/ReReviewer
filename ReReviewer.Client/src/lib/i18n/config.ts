// Языки интерфейса. Адреса страниц от языка не зависят: язык хранится в cookie, а proxy.ts переписывает запрос
// на /ru/... или /en/... (сегмент app/[lang]). Поэтому у каждой страницы язык известен из params уже при сборке.
// У знаков и критериев из базы есть английское название (local-title.ts). Остальные данные (имена, жанры, игры,
// материалы, тексты отзывов) не переводятся — их пишут модераторы и пользователи.
export const LOCALES = ["ru", "en"] as const;
export type Locale = (typeof LOCALES)[number];

export const DEFAULT_LOCALE: Locale = "ru";

export const LOCALE_COOKIE = "locale";

// Год: язык выбирают редко, и выбор не должен теряться между визитами. Читает cookie только сервер.
export const LOCALE_COOKIE_OPTIONS = {
  httpOnly: true,
  sameSite: "lax",
  path: "/",
  maxAge: 60 * 60 * 24 * 365,
} as const;

// Название языка на нём самом — так его узнает тот, кто другого языка не знает.
export const LOCALE_NAMES: Record<Locale, string> = {
  ru: "Русский",
  en: "English",
};

// Для Intl: даты, числа, проценты.
export const INTL_LOCALES: Record<Locale, string> = {
  ru: "ru-RU",
  en: "en-US",
};

export const isLocale = (value: unknown): value is Locale =>
  LOCALES.includes(value as Locale);

export const toLocale = (value: unknown): Locale =>
  isLocale(value) ? value : DEFAULT_LOCALE;
