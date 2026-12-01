import { Geist_Mono, Manrope, Unbounded } from "next/font/google";
import type { ReactNode } from "react";
import { SiteHeader } from "@/components/site-header";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { LocaleProvider } from "@/lib/i18n/provider";
import { Providers } from "./[lang]/providers";
import "./globals.css";

const manrope = Manrope({
  variable: "--font-sans",
  subsets: ["latin", "cyrillic"],
});

// Только для заголовков страниц и крупных оценок (класс font-display).
const unbounded = Unbounded({
  variable: "--font-unbounded",
  subsets: ["latin", "cyrillic"],
  weight: ["500", "700"],
});

const geistMono = Geist_Mono({
  variable: "--font-geist-mono",
  subsets: ["latin", "cyrillic"],
});

// Документ целиком: шрифты, шапка, подвал и провайдеры. Общий для корневого layout ([lang]/layout.tsx) и страницы 404
// для адресов, которых нет (global-not-found.tsx): её Next.js рендерит без layout.
export function Document({ locale, children }: { locale: Locale; children: ReactNode }) {
  return (
    <html
      lang={locale}
      className={`dark ${manrope.variable} ${unbounded.variable} ${geistMono.variable} h-full antialiased`}
    >
      <body className="flex min-h-full flex-col">
        <LocaleProvider locale={locale}>
          <Providers>
            <SiteHeader locale={locale} />
            <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-8 sm:px-6">{children}</main>
            <footer className="border-t">
              <div className="mx-auto w-full max-w-6xl px-4 py-6 text-sm text-muted-foreground sm:px-6">
                {getDictionary(locale).footer}
              </div>
            </footer>
          </Providers>
        </LocaleProvider>
      </body>
    </html>
  );
}
