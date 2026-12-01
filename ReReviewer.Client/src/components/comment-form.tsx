"use client";

import { useId, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { addComment } from "@/lib/discussion/actions";
import { MAX_COMMENT_LENGTH } from "@/lib/discussion/types";
import { useSignIn } from "@/lib/discussion/use-sign-in";
import { useDictionary } from "@/lib/i18n/provider";

// Новый комментарий или ответ (parentId). Текст остаётся в поле, пока API его не принял.
export function CommentForm({ reviewId, parentId, onAdded, onCancel }: {
  reviewId: string;
  parentId: string | null;
  onAdded: () => Promise<void>;
  onCancel?: () => void;
}) {
  const { common, discussion: t } = useDictionary();
  const signIn = useSignIn();
  const id = useId();
  const [text, setText] = useState("");
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    if (!text.trim()) return setError(t.textMissing);

    setError(null);
    setPending(true);
    try {
      const result = await addComment(reviewId, parentId, text);
      if (result.ok) {
        setText("");
        await onAdded();
      } else if (result.signIn) signIn();
      else setError(result.error);
    } catch {
      setError(t.commentFailed);
    } finally {
      setPending(false);
    }
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-2">
      <Label htmlFor={id} className="sr-only">{parentId ? t.yourReply : t.yourComment}</Label>
      <Textarea
        id={id}
        rows={2}
        maxLength={MAX_COMMENT_LENGTH}
        autoFocus={parentId !== null}
        value={text}
        onChange={(event) => setText(event.target.value)}
        placeholder={parentId ? t.yourReply : t.yourComment}
      />
      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <div className="flex flex-wrap items-center gap-2">
        <Button type="submit" size="sm" disabled={pending}>{pending ? common.sending : t.send}</Button>
        {onCancel && <Button type="button" variant="ghost" size="sm" disabled={pending} onClick={onCancel}>{common.cancel}</Button>}
        {text.length > MAX_COMMENT_LENGTH * 0.9 && (
          <span className="text-xs text-muted-foreground tabular-nums">{text.length} / {MAX_COMMENT_LENGTH}</span>
        )}
      </div>
    </form>
  );
}
