"use client";

import { Menu } from "@base-ui/react/menu";
import { cn } from "cn";
import { ArrowDownWideNarrow, Check, ChevronDown, LoaderCircle } from "lucide-react";
import { useRouter } from "next/navigation";
import { useLayoutEffect, useOptimistic, useState, useTransition } from "react";
import { buttonVariants } from "@/components/ui/button";
import { useDictionary } from "@/lib/i18n/provider";
import { isSort, SORTS, type Sort } from "@/lib/sort";

// Выпадающий список «Сначала новые / Сначала старые / Больше лайков». pending — новый порядок ещё загружается.
export function SortMenu({ value, onChange, pending = false, className }: {
  value: Sort;
  onChange: (sort: Sort) => void;
  pending?: boolean;
  className?: string;
}) {
  const t = useDictionary().sort;
  const [open, setOpen] = useState(false);

  // Ушли со страницы кнопкой браузера «Назад»: Next.js хранит её скрытой, и список не должен остаться открытым.
  useLayoutEffect(() => () => setOpen(false), []);

  return (
    // modal={false}: список не блокирует прокрутку, и страница не сдвигается на ширину полосы прокрутки.
    <Menu.Root open={open} onOpenChange={setOpen} modal={false}>
      {/* Видимый текст — выбранный порядок, а в названии кнопки сказано, что это сортировка. */}
      <Menu.Trigger
        aria-label={`${t.label}: ${t.options[value]}`}
        aria-busy={pending}
        className={cn(buttonVariants({ variant: "ghost", size: "sm" }), "group/sort gap-1.5 text-muted-foreground", className)}
      >
        {pending
          ? <LoaderCircle aria-hidden="true" className="size-3.5 animate-spin" />
          : <ArrowDownWideNarrow aria-hidden="true" className="size-3.5" />}
        {t.options[value]}
        <ChevronDown
          aria-hidden="true"
          className="size-3.5 transition-transform group-data-popup-open/sort:rotate-180"
        />
      </Menu.Trigger>
      <Menu.Portal>
        <Menu.Positioner align="start" sideOffset={6} className="z-50 outline-none">
          <Menu.Popup className="min-w-44 origin-(--transform-origin) rounded-xl border bg-popover p-1 text-popover-foreground shadow-lg outline-none transition-[scale,opacity] duration-100 data-ending-style:scale-95 data-ending-style:opacity-0 data-starting-style:scale-95 data-starting-style:opacity-0">
            <Menu.RadioGroup
              value={value}
              onValueChange={(next: unknown) => {
                if (isSort(next) && next !== value) onChange(next);
              }}
              aria-label={t.label}
            >
              {SORTS.map((sort) => (
                <Menu.RadioItem
                  key={sort}
                  value={sort}
                  closeOnClick
                  className="flex min-h-9 cursor-pointer items-center gap-2.5 rounded-lg px-2.5 text-sm outline-none select-none data-checked:font-semibold data-highlighted:bg-accent data-highlighted:text-accent-foreground"
                >
                  {t.options[sort]}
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

// Порядок отзывов хранится в адресе (?sort=): ссылкой можно поделиться, а первая страница приходит с сервера уже
// в нужном порядке. hrefs — адрес этой же страницы в каждом порядке. Выбранный порядок виден сразу, до ответа сервера.
export function SortLinks({ value, hrefs, className }: { value: Sort; hrefs: Record<Sort, string>; className?: string }) {
  const router = useRouter();
  const [pending, startTransition] = useTransition();
  const [shown, setShown] = useOptimistic(value);

  return (
    <SortMenu
      value={shown}
      pending={pending}
      className={className}
      onChange={(sort) =>
        startTransition(() => {
          setShown(sort);
          router.replace(hrefs[sort], { scroll: false });
        })}
    />
  );
}
