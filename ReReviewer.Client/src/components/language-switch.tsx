"use client";

import { Menu } from "@base-ui/react/menu";
import { cn } from "cn";
import { Check, ChevronDown } from "lucide-react";
import { useTransition } from "react";
import { Flag } from "@/components/flag";
import { buttonVariants } from "@/components/ui/button";
import { setLocale } from "@/lib/i18n/actions";
import { LOCALE_NAMES, LOCALES, type Locale } from "@/lib/i18n/config";
import { useDictionary, useLocale } from "@/lib/i18n/provider";

// Выбор языка в шапке: выпадающий список с флагами. Адрес не меняется: язык хранится в cookie, а proxy.ts по ней
// выбирает сегмент [lang]. После смены — полная загрузка страницы, а не router.refresh: язык — корневой сегмент, поэтому
// страница всё равно создаётся заново (неотправленное в формах теряется), а прежняя копия на старом языке осталась бы
// скрытой (Activity) и при обратном переключении всплыла бы со старыми данными. Полная загрузка сбрасывает и её,
// и кэш TanStack Query.
export function LanguageSwitch() {
  const current = useLocale();
  const t = useDictionary();
  const [pending, startTransition] = useTransition();

  const choose = (locale: Locale) => {
    if (locale === current) return;

    startTransition(async () => {
      await setLocale(locale);
      window.location.reload();
    });
  };

  return (
    // modal={false}: список не блокирует прокрутку, и страница не сдвигается на ширину полосы прокрутки.
    <Menu.Root modal={false}>
      {/* На телефоне — только флаг, чтобы меню занимало меньше места. Язык назван в подписи кнопки. */}
      <Menu.Trigger
        disabled={pending}
        aria-label={`${t.language}: ${LOCALE_NAMES[current]}`}
        className={cn(buttonVariants({ variant: "outline", size: "sm" }), "group/language gap-1.5 px-2")}
      >
        <Flag locale={current} />
        <span className="hidden sm:inline">{LOCALE_NAMES[current]}</span>
        <ChevronDown
          aria-hidden="true"
          className="size-3.5 text-muted-foreground transition-transform group-data-popup-open/language:rotate-180"
        />
      </Menu.Trigger>
      <Menu.Portal>
        <Menu.Positioner align="end" sideOffset={6} className="z-50 outline-none">
          <Menu.Popup className="min-w-40 origin-(--transform-origin) rounded-xl border bg-popover p-1 text-popover-foreground shadow-lg outline-none transition-[scale,opacity] duration-100 data-ending-style:scale-95 data-ending-style:opacity-0 data-starting-style:scale-95 data-starting-style:opacity-0">
            <Menu.RadioGroup value={current} onValueChange={choose} aria-label={t.language}>
              {LOCALES.map((locale) => (
                <Menu.RadioItem
                  key={locale}
                  value={locale}
                  closeOnClick
                  lang={locale}
                  className="flex min-h-9 cursor-pointer items-center gap-2.5 rounded-lg px-2.5 text-sm outline-none select-none data-checked:font-semibold data-highlighted:bg-accent data-highlighted:text-accent-foreground"
                >
                  <Flag locale={locale} />
                  {LOCALE_NAMES[locale]}
                  <Menu.RadioItemIndicator className="ml-auto text-primary">
                    <Check aria-hidden="true" className="size-4" />
                  </Menu.RadioItemIndicator>
                </Menu.RadioItem>
              ))}
            </Menu.RadioGroup>
          </Menu.Popup>
        </Menu.Positioner>
      </Menu.Portal>
    </Menu.Root>
  );
}
