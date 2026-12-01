import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { isLocale, LOCALES } from "@/lib/i18n/config";
import { pageDictionary } from "@/lib/i18n/server";
import { Document } from "../document";

// Оба языка известны при сборке: статическая оболочка каждой страницы собирается на каждом из них.
export function generateStaticParams() {
  return LOCALES.map((lang) => ({ lang }));
}

export async function generateMetadata(): Promise<Metadata> {
  const t = await pageDictionary();

  return {
    metadataBase: new URL(process.env.SITE_URL ?? "http://localhost:3000"),
    title: {
      default: t.meta.siteTitle,
      template: "%s — ReReviewer",
    },
    description: t.meta.description,
    openGraph: {
      siteName: "ReReviewer",
      locale: t.meta.ogLocale,
      type: "website",
    },
  };
}

// Сюда запрос приходит уже с языком: proxy.ts переписывает /reviewers/... на /ru/reviewers/... или /en/....
// Незнакомый «язык» — это адрес, который proxy.ts не трогает (например, файл с расширением), его здесь нет.
export default async function RootLayout({ children, params }: LayoutProps<"/[lang]">) {
  const { lang } = await params;
  if (!isLocale(lang)) notFound();

  return <Document locale={lang}>{children}</Document>;
}
