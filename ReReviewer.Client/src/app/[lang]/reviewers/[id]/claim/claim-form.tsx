"use client";

import { useActionState } from "react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { useDictionary } from "@/lib/i18n/provider";
import type { ClaimFormState } from "@/lib/requests/actions";

export function ClaimForm({ action }: { action: (state: ClaimFormState, form: FormData) => Promise<ClaimFormState> }) {
  const [state, formAction, pending] = useActionState(action, undefined);
  const { common, claimPage: t } = useDictionary();

  return (
    <form action={formAction} className="flex flex-col gap-6 rounded-3xl border bg-card p-6">
      {state?.error && (
        <Alert variant="destructive">
          <AlertDescription>{state.error}</AlertDescription>
        </Alert>
      )}

      <div className="flex flex-col gap-2">
        <Label htmlFor="note">{t.note}</Label>
        <Textarea
          id="note"
          name="note"
          rows={5}
          required
          maxLength={1000}
          defaultValue={state?.values.note}
          placeholder={t.notePlaceholder}
        />
        <p className="text-sm text-muted-foreground">{t.noteHint}</p>
      </div>

      <div className="flex flex-col gap-2">
        <Button type="submit" size="lg" disabled={pending} className="h-12 self-start px-5 text-base font-bold">
          {pending ? common.sending : t.submit}
        </Button>
        <p className="text-sm text-muted-foreground">{t.hint}</p>
      </div>
    </form>
  );
}
