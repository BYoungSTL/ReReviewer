"use client";

import { Trash2 } from "lucide-react";
import { useActionState, useLayoutEffect, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { useDictionary } from "@/lib/i18n/provider";
import { deleteNews } from "@/lib/news/actions";

// Удаление — в два нажатия: «Удалить», потом «Да, удалить». После удаления Server Action уводит к списку новостей.
export function DeleteNewsButton({ id }: { id: string }) {
  const { common, news: t } = useDictionary();
  const [state, action, pending] = useActionState(deleteNews.bind(null, id), undefined);
  const [confirming, setConfirming] = useState(false);
  const deleteButton = useRef<HTMLButtonElement>(null);

  // Кнопки подтверждения исчезают: фокус возвращается на «Удалить», а не теряется.
  const cancel = () => {
    setConfirming(false);
    requestAnimationFrame(() => deleteButton.current?.focus());
  };

  // Ушли со страницы кнопкой браузера «Назад»: Next.js хранит её скрытой, и подтверждение не должно ждать там.
  useLayoutEffect(() => () => setConfirming(false), []);

  return (
    <>
      {confirming ? (
        <form action={action} className="flex flex-wrap items-center gap-2">
          <Button type="submit" variant="destructive" autoFocus disabled={pending}>{pending ? t.deleting : t.deleteConfirm}</Button>
          <Button type="button" variant="ghost" disabled={pending} onClick={cancel}>{common.cancel}</Button>
        </form>
      ) : (
        <Button ref={deleteButton} type="button" variant="ghost" className="gap-2" onClick={() => setConfirming(true)}>
          <Trash2 aria-hidden="true" className="size-4" />
          {t.delete}
        </Button>
      )}
      {state?.error && <p role="alert" className="w-full text-sm text-destructive">{state.error}</p>}
    </>
  );
}
