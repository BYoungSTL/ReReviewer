"use client";

import { MessageSquare } from "lucide-react";
import { useId, useState } from "react";
import { Comments } from "@/components/comments";
import { ReportButton } from "@/components/report-button";
import { Button } from "@/components/ui/button";
import { VoteButtons } from "@/components/vote-buttons";
import type { ReviewReactionsViewModel } from "@/lib/api/schema";
import { voteReview } from "@/lib/discussion/actions";
import { withVote, type Vote } from "@/lib/discussion/types";
import { useSignIn } from "@/lib/discussion/use-sign-in";
import { useDictionary } from "@/lib/i18n/provider";

export type ReactionsUpdate = (current: ReviewReactionsViewModel) => ReviewReactionsViewModel;

// Голоса и комментарии под опубликованным отзывом. Комментарии загружаются, когда их открывают.
// onChange — чтобы список, который хранит отзывы у себя (ReviewsList), не показал потом прежние голоса.
// avatarShown — в карточке видна аватарка автора, и на неё тоже можно пожаловаться.
export function ReviewDiscussion({ reactions: initial, authorId, viewerId, avatarShown = false, onChange }: {
  reactions: ReviewReactionsViewModel;
  authorId: string;
  viewerId: string | null;
  avatarShown?: boolean;
  onChange?: (reviewId: string, update: ReactionsUpdate) => void;
}) {
  const t = useDictionary().discussion;
  const signIn = useSignIn();
  const commentsId = useId();
  const [open, setOpen] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Голос виден сразу, до ответа API. Свежие данные с сервера (новый объект в initial) заменяют показанные.
  const [reactions, setReactions] = useState(initial);
  const [source, setSource] = useState(initial);
  if (source !== initial) {
    setSource(initial);
    setReactions(initial);
  }

  // Изменение — функцией от текущих значений: пока отправляется комментарий, можно успеть проголосовать, и наоборот.
  const update = (change: ReactionsUpdate) => {
    setReactions(change);
    onChange?.(initial.reviewId, change);
  };

  async function vote(type: Vote | null) {
    if (viewerId === null) return signIn();

    const { likeCount, dislikeCount, myVote } = reactions;
    const rollback = () => setReactions((current) => ({ ...current, likeCount, dislikeCount, myVote }));
    setError(null);
    setPending(true);
    setReactions((current) => withVote(current, type));
    try {
      const result = await voteReview(initial.reviewId, type);
      if (result.ok) update(() => result.data);
      else {
        rollback();
        if (result.signIn) signIn();
        else setError(result.error);
      }
    } catch {
      rollback();
      setError(t.voteFailed);
    } finally {
      setPending(false);
    }
  }

  return (
    <div className="flex flex-col gap-4 border-t pt-3">
      <div className="flex flex-wrap items-center gap-x-1.5 gap-y-2 sm:gap-x-3">
        <VoteButtons
          votes={reactions}
          pending={pending}
          disabledReason={viewerId === authorId ? t.ownReview : undefined}
          onVote={vote}
        />
        <Button
          type="button"
          variant="ghost"
          size="sm"
          aria-expanded={open}
          aria-controls={commentsId}
          onClick={() => setOpen((current) => !current)}
          className="gap-1.5"
        >
          <MessageSquare aria-hidden="true" className="size-3.5" />
          {t.commentCount(reactions.commentCount)}
        </Button>
        {viewerId !== authorId && (
          <ReportButton
            subjects={[
              { target: "Review", id: initial.reviewId },
              ...(avatarShown ? [{ target: "Avatar" as const, id: authorId }] : []),
            ]}
            viewerId={viewerId}
            compact
            className="ml-auto"
          />
        )}
      </div>
      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <div id={commentsId} hidden={!open}>
        {open && (
          <Comments
            reviewId={initial.reviewId}
            viewerId={viewerId}
            onCountChange={(change) => update((current) => ({ ...current, commentCount: Math.max(0, current.commentCount + change) }))}
          />
        )}
      </div>
    </div>
  );
}
