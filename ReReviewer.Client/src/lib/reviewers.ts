import type { ReviewerViewModel } from "@/lib/api/schema";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";

type Outlet = ReviewerViewModel["outlets"][number];

// Издание без даты окончания — текущее место работы.
export const currentOutlets = (reviewer: ReviewerViewModel) =>
  reviewer.outlets.filter((outlet) => outlet.endedAt === null);

export const pastOutlets = (reviewer: ReviewerViewModel) =>
  reviewer.outlets.filter((outlet) => outlet.endedAt !== null);

// Подпись под именем в карточке: где работает сейчас.
export const outletLine = (reviewer: ReviewerViewModel, locale: Locale) =>
  currentOutlets(reviewer).map((outlet) => outlet.outletName).join(", ") || getDictionary(locale).common.independent;

// Русские названия сервисов по-английски пишутся иначе.
const LOCAL_LINK_LABELS: Record<Locale, Record<string, string>> = {
  ru: { "vk.com": "ВКонтакте", "dzen.ru": "Дзен" },
  en: { "vk.com": "VK", "dzen.ru": "Dzen" },
};

const LINK_LABELS: Record<string, string> = {
  "youtube.com": "YouTube",
  "youtu.be": "YouTube",
  "t.me": "Telegram",
  "twitch.tv": "Twitch",
  "x.com": "X",
  "twitter.com": "X",
  "boosty.to": "Boosty",
};

// Подпись ссылки обзорщика: название известного сервиса или домен без www.
export function linkLabel(url: string, locale: Locale) {
  try {
    const host = new URL(url).hostname.replace(/^www\./, "");

    return LOCAL_LINK_LABELS[locale][host] ?? LINK_LABELS[host] ?? host;
  } catch {
    return url;
  }
}

// «Игровой вестник, 2016–2021». Даты приходят как «2016-01-15».
export const outletPeriod = (outlet: Outlet) =>
  [outlet.startedAt?.slice(0, 4), outlet.endedAt?.slice(0, 4)].filter(Boolean).join("–");
