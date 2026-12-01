"use client";

import { cn } from "cn";
import { ThumbsDown, ThumbsUp } from "lucide-react";
import { buttonVariants } from "@/components/ui/button";
import type { Vote, Votes } from "@/lib/discussion/types";
import { useDictionary } from "@/lib/i18n/provider";

// Лайк и дизлайк. Повторное нажатие на свой голос снимает его. disabledReason — почему голосовать нельзя (своё).
export function VoteButtons({ votes, pending, disabledReason, onVote }: {
  votes: Votes;
  pending: boolean;
  disabledReason?: string;
  onVote: (vote: Vote | null) => void;
}) {
  const t = useDictionary().discussion;
  const buttons = [
    { type: "Like", label: t.like, count: votes.likeCount, Icon: ThumbsUp, active: "border-score-high bg-score-high/15 text-score-high hover:bg-score-high/25 hover:text-score-high" },
    { type: "Dislike", label: t.dislike, count: votes.dislikeCount, Icon: ThumbsDown, active: "border-score-low bg-score-low/15 text-score-low hover:bg-score-low/25 hover:text-score-low" },
  ] as const;

  return (
    <div className="flex items-center gap-1.5">
      {buttons.map(({ type, label, count, Icon, active }) => {
        const mine = votes.myVote === type;

        return (
          // aria-disabled, а не disabled: у выключенной кнопки не видно подсказки, а во время отправки она теряла бы фокус.
          <button
            key={type}
            type="button"
            aria-pressed={mine}
            aria-label={`${label}: ${count}`}
            aria-disabled={pending || !!disabledReason}
            title={disabledReason ?? label}
            onClick={() => !pending && !disabledReason && onVote(mine ? null : type)}
            className={cn(
              buttonVariants({ variant: "outline", size: "sm" }),
              "min-w-12 gap-1.5 rounded-full px-2.5 tabular-nums",
              mine && active,
              disabledReason && "cursor-default text-muted-foreground hover:bg-transparent",
            )}
          >
            <Icon aria-hidden="true" className="size-3.5" />
            {count}
          </button>
        );
      })}
    </div>
  );
}
