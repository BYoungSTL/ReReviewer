"use client";

import { Button } from "@/components/ui/button";
import { useDictionary } from "@/lib/i18n/provider";

// Ошибка при рендере страницы — чаще всего API недоступен. Подробности — в логе сервера Next.js по error.digest.
export default function Error({ retry }: { error: unknown; retry: () => void }) {
  const t = useDictionary().error;

  return (
    <div className="flex flex-col items-start gap-4">
      <h1 className="text-3xl font-semibold tracking-tight">{t.title}</h1>
      <p className="text-muted-foreground">{t.text}</p>
      <Button variant="outline" onClick={() => retry()}>
        {t.retry}
      </Button>
    </div>
  );
}
