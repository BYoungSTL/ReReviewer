"use client";

import { Dialog } from "@base-ui/react/dialog";
import { cn } from "cn";
import { Flag } from "lucide-react";
import { useId, useLayoutEffect, useState, type FormEvent } from "react";
import { Button, buttonVariants } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { useSignIn } from "@/lib/discussion/use-sign-in";
import { useDictionary } from "@/lib/i18n/provider";
import { sendReport } from "@/lib/reports/actions";
import { MAX_REPORT_LENGTH, REPORT_REASONS, type ReportReason, type ReportSubject } from "@/lib/reports/types";

// «Пожаловаться»: окно с причиной и пояснением. subjects — на что можно пожаловаться отсюда: у отзыва и комментария
// это они сами и аватарка автора, если она видна. Гостя кнопка уводит на вход и обратно.
// На своё жаловаться нельзя: кнопку у своего страница не показывает.
// compact — на телефоне только значок: рядом голоса, «Ответить» и «Удалить».
export function ReportButton({ subjects, viewerId, label, compact = false, className }: {
  subjects: ReportSubject[];
  viewerId: string | null;
  label?: string;
  compact?: boolean;
  className?: string;
}) {
  const t = useDictionary().reports;
  const signIn = useSignIn();
  const [open, setOpen] = useState(false);

  // Ушли со страницы кнопкой браузера «Назад»: Next.js хранит её скрытой, и окно не должно остаться открытым.
  useLayoutEffect(() => () => setOpen(false), []);

  return (
    // disablePointerDismissal: случайный щелчок мимо окна не должен стирать написанное.
    <Dialog.Root
      open={open}
      onOpenChange={(next) => (next && viewerId === null ? signIn() : setOpen(next))}
      disablePointerDismissal
    >
      <Dialog.Trigger
        title={compact ? label ?? t.report : undefined}
        className={cn(buttonVariants({ variant: "ghost", size: "sm" }), "gap-1.5 text-muted-foreground", compact && "px-2 sm:px-2.5", className)}
      >
        <Flag aria-hidden="true" className="size-3.5" />
        <span className={compact ? "sr-only sm:not-sr-only" : undefined}>{label ?? t.report}</span>
      </Dialog.Trigger>
      <Dialog.Portal>
        <Dialog.Backdrop className="fixed inset-0 z-50 min-h-dvh bg-black/60 transition-opacity duration-150 data-ending-style:opacity-0 data-starting-style:opacity-0 supports-[-webkit-touch-callout:none]:absolute" />
        {/* Прокручивается слой, а не окно: на низком экране или с клавиатурой телефона окно не обрезается. */}
        <Dialog.Viewport className="fixed inset-0 z-50 flex overflow-y-auto overscroll-contain p-4">
          <Dialog.Popup className="m-auto flex w-full max-w-md flex-col gap-5 rounded-3xl border bg-popover p-6 text-popover-foreground shadow-lg outline-none transition-[scale,opacity] duration-150 data-ending-style:scale-95 data-ending-style:opacity-0 data-starting-style:scale-95 data-starting-style:opacity-0">
            <ReportForm
              subjects={subjects}
              onSignIn={() => {
                setOpen(false);
                signIn();
              }}
            />
          </Dialog.Popup>
        </Dialog.Viewport>
      </Dialog.Portal>
    </Dialog.Root>
  );
}

// Окно каждый раз открывается с пустой формой: закрытое, оно убирается со страницы вместе с состоянием.
function ReportForm({ subjects, onSignIn }: { subjects: ReportSubject[]; onSignIn: () => void }) {
  const { common, reports: t } = useDictionary();
  const id = useId();
  const [subject, setSubject] = useState(subjects[0]);
  const [reason, setReason] = useState<ReportReason | null>(null);
  const [text, setText] = useState("");
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [sent, setSent] = useState(false);
  const textRequired = reason === "Other";

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    if (reason === null) return setError(t.reasonMissing);
    if (textRequired && !text.trim()) return setError(t.textMissing);

    setError(null);
    setPending(true);
    try {
      const result = await sendReport(subject.target, subject.id, reason, text);
      if (result.ok) setSent(true);
      else if (result.signIn) onSignIn();
      else setError(result.error);
    } catch {
      setError(t.failed);
    } finally {
      setPending(false);
    }
  }

  if (sent)
    return (
      <>
        <div className="flex flex-col gap-2">
          <Dialog.Title className="font-display text-xl font-bold">{t.sentTitle}</Dialog.Title>
          <Dialog.Description role="status" className="text-muted-foreground">{t.sentText}</Dialog.Description>
        </div>
        {/* Кнопка отправки исчезла вместе с формой: фокус переходит сюда, а не теряется. */}
        <Dialog.Close autoFocus className={cn(buttonVariants(), "self-start")}>{t.close}</Dialog.Close>
      </>
    );

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-5">
      <div className="flex flex-col gap-2">
        <Dialog.Title className="font-display text-xl font-bold">{t.titles[subject.target]}</Dialog.Title>
        <Dialog.Description className="text-sm text-muted-foreground">{t.hint}</Dialog.Description>
      </div>

      {subjects.length > 1 && (
        <Choice
          legend={t.subject}
          name={`${id}-subject`}
          options={subjects.map(({ target }) => ({ value: target, label: t.subjects[target] }))}
          value={subject.target}
          onChange={(target) => setSubject(subjects.find((option) => option.target === target) ?? subject)}
        />
      )}
      <Choice
        legend={t.reason}
        name={`${id}-reason`}
        options={REPORT_REASONS.map((value) => ({ value, label: t.reasons[value] }))}
        value={reason}
        onChange={setReason}
      />

      <div className="flex flex-col gap-2">
        <Label htmlFor={`${id}-text`}>{textRequired ? t.textRequired : t.textOptional}</Label>
        <Textarea
          id={`${id}-text`}
          rows={3}
          maxLength={MAX_REPORT_LENGTH}
          aria-required={textRequired}
          value={text}
          onChange={(event) => setText(event.target.value)}
          className="max-h-60"
        />
        {text.length > MAX_REPORT_LENGTH * 0.9 && (
          <span className="text-xs text-muted-foreground tabular-nums">{text.length} / {MAX_REPORT_LENGTH}</span>
        )}
      </div>

      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={pending}>{pending ? common.sending : t.send}</Button>
        <Dialog.Close disabled={pending} className={buttonVariants({ variant: "ghost" })}>{common.cancel}</Dialog.Close>
      </div>
    </form>
  );
}

function Choice<T extends string>({ legend, name, options, value, onChange }: {
  legend: string;
  name: string;
  options: { value: T; label: string }[];
  value: T | null;
  onChange: (value: T) => void;
}) {
  return (
    <fieldset className="flex flex-col">
      <legend className="pb-1 text-sm font-medium">{legend}</legend>
      {options.map((option) => (
        <label key={option.value} className="flex min-h-9 cursor-pointer items-center gap-2.5 text-sm">
          <input
            type="radio"
            name={name}
            value={option.value}
            checked={value === option.value}
            onChange={() => onChange(option.value)}
            className="size-4 shrink-0 accent-primary"
          />
          {option.label}
        </label>
      ))}
    </fieldset>
  );
}
