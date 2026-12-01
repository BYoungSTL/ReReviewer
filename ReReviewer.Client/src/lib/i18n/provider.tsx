"use client";

import { createContext, useContext, type ReactNode } from "react";
import { DEFAULT_LOCALE, type Locale } from "./config";
import { getDictionary } from "./dictionaries";

const LocaleContext = createContext<Locale>(DEFAULT_LOCALE);

// Язык для клиентских компонентов. Его задаёт корневой layout по сегменту [lang], поэтому он известен при сборке.
export function LocaleProvider({ locale, children }: { locale: Locale; children: ReactNode }) {
  return <LocaleContext value={locale}>{children}</LocaleContext>;
}

export const useLocale = () =>
  useContext(LocaleContext);

export const useDictionary = () =>
  getDictionary(useLocale());
