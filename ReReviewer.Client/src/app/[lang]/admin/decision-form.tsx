"use client";

import { useActionState } from "react";
import { Button } from "@/components/ui/button";
import type { AdminActionState } from "@/lib/admin/actions";
import { useDictionary } from "@/lib/i18n/provider";

// Решение модератора по отзыву, заявке или номинациям: нажатая кнопка передаёт decision = approve или reject.
export function DecisionForm({ action, approveLabel }: {
  action: (state: AdminActionState, form: FormData) => Promise<AdminActionState>;
  approveLabel?: string;
}) {
  const [state, formAction, pending] = useActionState(action, undefined);
  const t = useDictionary().admin;

  return (
    <form action={formAction} className="flex flex-col gap-2 border-t pt-3">
      {state?.error && <p className="text-sm text-destructive">{state.error}</p>}
      <div className="flex flex-wrap gap-2">
        <Button type="submit" name="decision" value="approve" size="sm" disabled={pending}>
          {approveLabel ?? t.approve}
        </Button>
        <Button type="submit" name="decision" value="reject" variant="outline" size="sm" disabled={pending}>
          {t.reject}
        </Button>
      </div>
    </form>
  );
}
