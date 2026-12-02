"use client";

import { keepPreviousData, useInfiniteQuery, useQueryClient, type InfiniteData } from "@tanstack/react-query";
import { cn } from "cn";
import Link from "next/link";
import { useState } from "react";
import { Avatar } from "@/components/avatar";
import { CommentForm } from "@/components/comment-form";
import { ReportButton } from "@/components/report-button";
import { SortMenu } from "@/components/sort-menu";
import { Button } from "@/components/ui/button";
import { VoteButtons } from "@/components/vote-buttons";
import type { PagedViewModelOfReviewCommentViewModel, ReviewCommentViewModel } from "@/lib/api/schema";
import { avatarUrl } from "@/lib/avatar";
import { deleteComment, loadComments, voteComment } from "@/lib/discussion/actions";
import { withVote, type Vote, type Votes } from "@/lib/discussion/types";
import { useSignIn } from "@/lib/discussion/use-sign-in";
import { formatDate } from "@/lib/format";
import { useDictionary, useLocale } from "@/lib/i18n/provider";
import { DEFAULT_SORT, type Sort } from "@/lib/sort";

type Pages = InfiniteData<PagedViewModelOfReviewCommentViewModel, number>;

// Комментарии отзыва: верхний уровень — в выбранном порядке (сначала новые), ответы под каждым — от старых к новым.
// viewerId в ключе запроса: у каждого пользователя свои голоса и право удалять.
export function Comments({ reviewId, viewerId, onCountChange }: {
  reviewId: string;
  viewerId: string | null;
  onCountChange: (change: number) => void;
}) {
  const t = useDictionary().discussion;
  const signIn = useSignIn();
  const queryClient = useQueryClient();
  const [sort, setSort] = useState<Sort>(DEFAULT_SORT);
  // Списки этого отзыва во всех порядках: голос и новый комментарий меняют их все.
  const allSorts = ["comments", reviewId, viewerId];
  const { data, error, isPending, isPlaceholderData, hasNextPage, fetchNextPage, isFetchingNextPage, refetch } = useInfiniteQuery({
    queryKey: [...allSorts, sort],
    queryFn: async ({ pageParam }) => {
      const result = await loadComments(reviewId, pageParam, sort);
      if (!result.ok) throw new Error(result.error);

      return result.data;
    },
    initialPageParam: 1,
    getNextPageParam: (last) => (last.page < last.totalPages ? last.page + 1 : undefined),
    // Пока загружается другой порядок, виден прежний: форма и список не пропадают.
    placeholderData: keepPreviousData,
    // Обсуждение открывают, чтобы прочитать его сейчас. Но Server Actions выполняются по одному, поэтому без перезапросов
    // при каждом возврате в окно, а повтор — по кнопке.
    staleTime: 0,
    refetchOnWindowFocus: false,
    retry: false,
  });

  // Пока страницы листали, порядок мог измениться (новый комментарий, лайки), и комментарий с одной страницы пришёл бы
  // ещё раз на следующей.
  const comments = [...new Map(data?.pages.flatMap((page) => page.items).map((comment) => [comment.id, comment])).values()];

  const patch = (id: string, votes: Votes) =>
    queryClient.setQueriesData<Pages>({ queryKey: allSorts }, (current) => current && {
      ...current,
      pages: current.pages.map((page) => ({ ...page, items: page.items.map((comment) => patched(comment, id, votes)) })),
    });

  const changed = async (change: number) => {
    onCountChange(change);
    await queryClient.invalidateQueries({ queryKey: allSorts });
  };

  // Свой новый комментарий должен быть виден: в другом порядке он мог оказаться на ещё не загруженной странице.
  const added = async () => {
    setSort(DEFAULT_SORT);
    await changed(1);
  };

  if (isPending) return <p className="text-sm text-muted-foreground">{t.loading}</p>;
  if (error && !data)
    return (
      <div className="flex flex-wrap items-center gap-3">
        <p role="alert" className="text-sm text-destructive">{error.message}</p>
        <Button type="button" variant="outline" size="sm" onClick={() => refetch()}>{t.retry}</Button>
      </div>
    );

  const threadProps = { reviewId, viewerId, onPatch: patch, onChanged: changed };

  return (
    <div className="flex flex-col gap-5">
      {viewerId === null ? (
        <Button type="button" variant="outline" size="sm" className="self-start" onClick={signIn}>{t.signInToComment}</Button>
      ) : (
        <CommentForm key={viewerId} reviewId={reviewId} parentId={null} onAdded={added} />
      )}
      <SortMenu value={sort} onChange={setSort} pending={isPlaceholderData} className="-ml-2.5 self-start" />
      {comments.length === 0 && <p className="text-sm text-muted-foreground">{t.empty}</p>}
      {comments.length > 0 && (
        <ul aria-busy={isPlaceholderData} className={cn("flex flex-col gap-5 transition-opacity", isPlaceholderData && "opacity-60")}>
          {comments.map((comment) => <Thread key={comment.id} comment={comment} {...threadProps} />)}
        </ul>
      )}
      {error && <p role="alert" className="text-sm text-destructive">{error.message}</p>}
      {hasNextPage && (
        <Button type="button" variant="outline" size="sm" className="self-start" disabled={isFetchingNextPage} onClick={() => fetchNextPage()}>
          {isFetchingNextPage ? t.loading : t.more}
        </Button>
      )}
    </div>
  );
}

type ThreadProps = {
  comment: ReviewCommentViewModel;
  reviewId: string;
  viewerId: string | null;
  onPatch: (id: string, votes: Votes) => void;
  onChanged: (change: number) => Promise<void>;
};

// Комментарий верхнего уровня и ответы на него. Ответить можно только на него: уровень ответов один.
function Thread({ comment, ...props }: ThreadProps) {
  const t = useDictionary().discussion;
  const [replying, setReplying] = useState(false);

  return (
    <li className="flex flex-col gap-4">
      {comment.isDeleted
        ? <p className="text-sm text-muted-foreground italic">{t.deleted}</p>
        : <Comment comment={comment} {...props} onReply={() => setReplying((current) => !current)} replying={replying} />}
      {(replying || comment.replies.length > 0) && (
        <div className="flex flex-col gap-4 border-l pl-4 sm:ml-4">
          {comment.replies.length > 0 && (
            <ul className="flex flex-col gap-4">
              {comment.replies.map((reply) => (
                <li key={reply.id}>
                  <Comment comment={reply} {...props} />
                </li>
              ))}
            </ul>
          )}
          {replying && !comment.isDeleted && (
            <CommentForm
              reviewId={props.reviewId}
              parentId={comment.id}
              onAdded={async () => {
                setReplying(false);
                await props.onChanged(1);
              }}
              onCancel={() => setReplying(false)}
            />
          )}
        </div>
      )}
    </li>
  );
}

function Comment({ comment, viewerId, onPatch, onChanged, onReply, replying }: Omit<ThreadProps, "reviewId"> & {
  onReply?: () => void;
  replying?: boolean;
}) {
  const locale = useLocale();
  const { common, discussion: t } = useDictionary();
  const signIn = useSignIn();
  const [pending, setPending] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const name = comment.userName ?? "";

  async function vote(type: Vote | null) {
    if (viewerId === null) return signIn();

    setError(null);
    setPending(true);
    onPatch(comment.id, withVote(comment, type));
    try {
      const result = await voteComment(comment.id, type);
      onPatch(comment.id, result.ok ? result.data : comment);
      if (!result.ok && result.signIn) signIn();
      else if (!result.ok) setError(result.error);
    } catch {
      onPatch(comment.id, comment);
      setError(t.voteFailed);
    } finally {
      setPending(false);
    }
  }

  async function remove() {
    setError(null);
    setPending(true);
    try {
      const result = await deleteComment(comment.id);
      if (result.ok) await onChanged(-1);
      else if (result.signIn) signIn();
      else setError(result.error);
    } catch {
      setError(t.deleteFailed);
    } finally {
      setPending(false);
      setConfirming(false);
    }
  }

  return (
    <div className="flex gap-3">
      <Avatar
        id={comment.userReviewerId ?? comment.userId ?? comment.id}
        name={name}
        src={comment.userId ? avatarUrl(comment.userId, comment.userAvatarUpdatedAt) : null}
        size="xs"
      />
      <div className="flex min-w-0 flex-1 flex-col gap-1.5">
        <div className="flex flex-wrap items-baseline gap-x-2 text-sm">
          {comment.userReviewerId
            ? <Link href={`/reviewers/${comment.userReviewerId}`} className="font-bold break-words hover:underline">{name}</Link>
            : <span className="font-bold break-words">{name}</span>}
          <span className="text-muted-foreground">{formatDate(comment.createdAt, locale)}</span>
        </div>
        <p className="break-words whitespace-pre-line text-foreground/90">{comment.text}</p>
        <div className="flex flex-wrap items-center gap-x-2 gap-y-1.5">
          <VoteButtons
            votes={comment}
            pending={pending}
            disabledReason={viewerId !== null && comment.userId === viewerId ? t.ownComment : undefined}
            onVote={vote}
          />
          {onReply && (
            <Button type="button" variant="ghost" size="sm" aria-expanded={replying} onClick={viewerId === null ? signIn : onReply}>
              {t.reply}
            </Button>
          )}
          {comment.canDelete && (confirming ? (
            <>
              <Button type="button" variant="destructive" size="sm" disabled={pending} onClick={remove}>{t.deleteConfirm}</Button>
              <Button type="button" variant="ghost" size="sm" disabled={pending} onClick={() => setConfirming(false)}>{common.cancel}</Button>
            </>
          ) : (
            <Button type="button" variant="ghost" size="sm" onClick={() => setConfirming(true)}>{t.delete}</Button>
          ))}
          {comment.userId !== null && comment.userId !== viewerId && (
            <ReportButton
              subjects={[
                { target: "Comment", id: comment.id },
                ...(comment.userAvatarUpdatedAt !== null ? [{ target: "Avatar" as const, id: comment.userId }] : []),
              ]}
              viewerId={viewerId}
              compact
              className="ml-auto"
            />
          )}
        </div>
        {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      </div>
    </div>
  );
}

// Голоса меняются и у комментария верхнего уровня, и у ответа. Лишние поля ответа API (commentId) в кэш не попадают.
function patched(comment: ReviewCommentViewModel, id: string, votes: Votes): ReviewCommentViewModel {
  if (comment.id === id)
    return { ...comment, likeCount: votes.likeCount, dislikeCount: votes.dislikeCount, myVote: votes.myVote };

  return comment.replies.some((reply) => reply.id === id)
    ? { ...comment, replies: comment.replies.map((reply) => patched(reply, id, votes)) }
    : comment;
}
