import type { Locale } from "../config";
import { en } from "./en";
import { ru, type Dictionary } from "./ru";

export type { Dictionary };

// Словари небольшие и подключаются обычным импортом: ими пользуются и серверные, и клиентские компоненты.
const DICTIONARIES: Record<Locale, Dictionary> = { ru, en };

export const getDictionary = (locale: Locale): Dictionary =>
  DICTIONARIES[locale];
