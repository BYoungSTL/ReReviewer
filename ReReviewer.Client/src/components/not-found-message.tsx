"use client";

import Link from "next/link";
import { buttonVariants } from "@/components/ui/button";
import { useDictionary } from "@/lib/i18n/provider";

// Общий текст 404: и для адреса, которого нет (global-not-found.tsx), и для notFound() на странице ([lang]/not-found.tsx).
export function NotFoundMessage() {
  const t = useDictionary().notFound;

  return (
    <div className="flex flex-col items-start gap-4">
      <h1 className="text-3xl font-semibold tracking-tight">{t.title}</h1>
      <p className="text-muted-foreground">{t.text}</p>
      <Link href="/" className={buttonVariants({ variant: "outline" })}>
        {t.home}
      </Link>
    </div>
  );
}
