import type { Metadata } from "next";
import { cookies } from "next/headers";
import { Suspense } from "react";
import { NotFoundMessage } from "@/components/not-found-message";
import { LOCALE_COOKIE, toLocale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { Document } from "./document";

// Адрес, под которым нет страницы. Корневой layout лежит внутри [lang], и общий not-found.tsx без него собрать нельзя:
// Next.js отдал бы пустую оболочку, которую заполняет только JavaScript. Поэтому страница 404 — отдельный документ
// (experimental.globalNotFound), а язык она берёт из cookie: сегмента [lang] у неё нет.
async function locale() {
  return toLocale((await cookies()).get(LOCALE_COOKIE)?.value);
}

export async function generateMetadata(): Promise<Metadata> {
  const t = getDictionary(await locale());

  return { title: `${t.notFound.title} — ReReviewer`, robots: { index: false } };
}

// Suspense выше <html>: весь документ зависит от cookie, статической оболочки у этой страницы нет.
export default function GlobalNotFound() {
  return (
    <Suspense>
      <LocalizedNotFound />
    </Suspense>
  );
}

async function LocalizedNotFound() {
  return (
    <Document locale={await locale()}>
      <NotFoundMessage />
    </Document>
  );
}
