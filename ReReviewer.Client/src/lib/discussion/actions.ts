"use server";

import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { isGuid } from "@/lib/api/public";
import type {
  CommentVotesViewModel,
  PagedViewModelOfReviewCommentViewModel,
  ReviewCommentViewModel,
  ReviewReactionsViewModel,
} from "@/lib/api/schema";
import type { Dictionary } from "@/lib/i18n/dictionaries";
import { actionDictionary } from "@/lib/i18n/action-locale";
import { isSort, type Sort } from "@/lib/sort";
import { getReactions } from "./server";
import type { ActionResult, Vote } from "./types";

// Голоса и комментарии к отзывам. Чтение тоже здесь, а не через BFF-прокси: ему нужен токен (свой голос, право удалить),
// а прокси токен не добавляет. Кэш отзывов не сбрасывается: голосов и комментариев в нём нет.
// Вызываются из обработчиков, поэтому при истёкшем токене не redirect, а signIn: на вход уводит компонент.

const COMMENTS_PAGE_SIZE = 10;

type Api = Awaited<ReturnType<typeof userApi>>;
type Messages = Dictionary["discussion"];

export async function loadReactions(reviewIds: string[]): Promise<ReviewReactionsViewModel[]> {
  return getReactions(reviewIds);
}

export async function voteReview(reviewId: string, vote: Vote | null): Promise<ActionResult<ReviewReactionsViewModel>> {
  const params = { params: { path: { id: reviewId } } };

  return run([reviewId], (t) => t.voteFailed, (api) =>
    vote === null
      ? api.DELETE("/api/reviews/{id}/vote", params)
      : api.PUT("/api/reviews/{id}/vote", { ...params, body: { vote } }));
}

export async function loadComments(reviewId: string, page: number, sort: Sort): Promise<ActionResult<PagedViewModelOfReviewCommentViewModel>> {
  if (!Number.isInteger(page) || !isSort(sort)) return { ok: false, error: (await actionDictionary()).discussion.loadFailed, signIn: false };

  return run([reviewId], (t) => t.loadFailed, (api) =>
    api.GET("/api/comments", { params: { query: { reviewId, page, pageSize: COMMENTS_PAGE_SIZE, sort } } }));
}

export async function addComment(reviewId: string, parentId: string | null, text: string): Promise<ActionResult<ReviewCommentViewModel>> {
  return run(parentId === null ? [reviewId] : [reviewId, parentId], (t) => t.commentFailed, (api) =>
    api.POST("/api/comments", { body: { reviewId, parentId, text } }));
}

export async function deleteComment(commentId: string): Promise<ActionResult<true>> {
  return run([commentId], (t) => t.deleteFailed, async (api) => {
    const result = await api.DELETE("/api/comments/{id}", { params: { path: { id: commentId } } });

    return { data: true as const, error: result.error, response: result.response };
  });
}

export async function voteComment(commentId: string, vote: Vote | null): Promise<ActionResult<CommentVotesViewModel>> {
  const params = { params: { path: { id: commentId } } };

  return run([commentId], (t) => t.voteFailed, (api) =>
    vote === null
      ? api.DELETE("/api/comments/{id}/vote", params)
      : api.PUT("/api/comments/{id}/vote", { ...params, body: { vote } }));
}

// Server Action может вызвать кто угодно с чем угодно, поэтому Id проверяются до запроса; права и остальное проверяет API.
async function run<T>(
  ids: string[],
  fallback: (t: Messages) => string,
  send: (api: Api) => Promise<{ data?: T; error?: unknown; response: Response }>,
): Promise<ActionResult<T>> {
  const t = await actionDictionary();
  const failure = (error: string, signIn = false) => ({ ok: false as const, error, signIn });
  if (!ids.every((id) => typeof id === "string" && isGuid(id))) return failure(fallback(t.discussion));

  let result: Awaited<ReturnType<typeof send>>;
  try {
    result = await send(await userApi());
  } catch {
    return failure(t.common.apiUnavailable);
  }

  if (result.response.status === 401) return failure(t.discussion.signInAgain, true);
  if (!result.response.ok || result.data === undefined) {
    const message = problemMessage(result.error, fallback(t.discussion));

    return failure(t.discussion.known[message] ?? message);
  }

  return { ok: true, data: result.data };
}
