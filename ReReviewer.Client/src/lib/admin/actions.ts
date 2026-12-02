"use server";

import { refresh, updateTag } from "next/cache";
import { redirect } from "next/navigation";
import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { REVIEWS_TAG, reviewerTag, userTag } from "@/lib/api/public";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Действия раздела модерации. Права проверяет API: без нужной роли он ответит 403, что бы ни пришло из браузера.

export type AdminActionState = { error: string } | undefined;

type ApiResult = { error?: unknown; response: Response };

export async function moderateReview(
  reviewId: string,
  reviewerId: string,
  userId: string,
  _state: AdminActionState,
  form: FormData,
): Promise<AdminActionState> {
  const approve = form.get("decision") === "approve";

  return run("/admin/reviews", "decisionFailed", async () => {
    const api = await userApi();
    const params = { params: { path: { id: reviewId } } };
    const result = approve
      ? await api.POST("/api/reviews/{id}/approve", params)
      : await api.POST("/api/reviews/{id}/reject", params);

    // Одобренный отзыв появляется на страницах обзорщика и автора и меняет рейтинг, а новые материалы из него
    // появляются у обзорщика (они в том же кэше обзорщика). Отклонённый отзыв там и не был виден.
    if (approve && result.response.ok) {
      updateTag(reviewerTag(reviewerId));
      updateTag(userTag(userId));
    }

    return result;
  });
}

// Одобренная заявка создаёт обзорщика, и он сразу появляется в списке на главной.
// selfUserId — автор заявки «это я»: профиль привяжется к его аккаунту, и это видно на его странице.
export async function moderateSuggestion(
  suggestionId: string,
  selfUserId: string | null,
  _state: AdminActionState,
  form: FormData,
): Promise<AdminActionState> {
  const approve = form.get("decision") === "approve";

  return run("/admin/reviewers", "decisionFailed", async () => {
    const api = await userApi();
    const params = { params: { path: { id: suggestionId } } };
    const result = approve
      ? await api.POST("/api/suggestions/{id}/approve", params)
      : await api.POST("/api/suggestions/{id}/reject", params);

    if (approve && result.response.ok) {
      updateTag("reviewers");
      if (selfUserId) updateTag(userTag(selfUserId));
    }

    return result;
  });
}

// После одобрения профиль отмечается как подтверждённый и получает вкладку с отзывами автора запроса,
// а его страница /users/[id] начинает вести на профиль: сбрасываются оба кэша.
export async function moderateClaim(
  claimId: string,
  reviewerId: string,
  userId: string,
  _state: AdminActionState,
  form: FormData,
): Promise<AdminActionState> {
  const approve = form.get("decision") === "approve";

  return run("/admin/claims", "decisionFailed", async () => {
    const api = await userApi();
    const params = { params: { path: { id: claimId } } };
    const result = approve
      ? await api.POST("/api/claims/{id}/approve", params)
      : await api.POST("/api/claims/{id}/reject", params);

    // Список тоже: по нему настройки решают, какие профили ещё свободны.
    if (approve && result.response.ok) {
      updateTag(reviewerTag(reviewerId));
      updateTag("reviewers");
      updateTag(userTag(userId));
    }

    return result;
  });
}

// Одобренная заявка создаёт материал: он сразу появляется на странице обзорщика и в форме отзыва о нём.
export async function moderateMaterialSuggestion(
  suggestionId: string,
  reviewerId: string,
  _state: AdminActionState,
  form: FormData,
): Promise<AdminActionState> {
  const approve = form.get("decision") === "approve";

  return run("/admin/materials", "decisionFailed", async () => {
    const api = await userApi();
    const params = { params: { path: { id: suggestionId } } };
    const result = approve
      ? await api.POST("/api/materialsuggestions/{id}/approve", params)
      : await api.POST("/api/materialsuggestions/{id}/reject", params);

    if (approve && result.response.ok) updateTag(reviewerTag(reviewerId));

    return result;
  });
}

// Решение по номинациям пары «обзорщик + знак»: выдать знак или отклонить. Выданный знак виден в профиле
// и в карточке на главной, поэтому сбрасываются оба кэша.
export async function moderateNomination(
  reviewerId: string,
  badgeId: number,
  _state: AdminActionState,
  form: FormData,
): Promise<AdminActionState> {
  const approve = form.get("decision") === "approve";

  return run("/admin/badges", "decisionFailed", async () => {
    const api = await userApi();
    const params = { params: { path: { reviewerId, badgeId } } };
    const result = approve
      ? await api.POST("/api/nominations/{reviewerId}/{badgeId}/approve", params)
      : await api.POST("/api/nominations/{reviewerId}/{badgeId}/reject", params);

    if (approve && result.response.ok) {
      updateTag(reviewerTag(reviewerId));
      updateTag("reviewers");
    }

    return result;
  });
}

// Решение по жалобам на отзыв, комментарий или аватарку: убрать нарушение или отклонить жалобы.
// reported нужен только для кэша: что убрать, API определяет по самой жалобе.
export async function moderateReport(
  reportId: string,
  reported: { target: string; authorId: string | null; authorReviewerId: string | null; reviewerId: string | null },
  _state: AdminActionState,
  form: FormData,
): Promise<AdminActionState> {
  const approve = form.get("decision") === "approve";

  return run("/admin/reports", "decisionFailed", async () => {
    const api = await userApi();
    const params = { params: { path: { id: reportId } } };
    const result = approve
      ? await api.POST("/api/reports/{id}/approve", params)
      : await api.POST("/api/reports/{id}/reject", params);

    // Комментарии не кэшируются. Снятый отзыв уходит со страниц обзорщика и автора, а аватарка видна ещё и у всех
    // отзывов автора — у каких обзорщиков, здесь неизвестно.
    if (approve && result.response.ok && reported.target !== "Comment") {
      if (reported.authorId) updateTag(userTag(reported.authorId));
      if (reported.reviewerId) updateTag(reviewerTag(reported.reviewerId));
      if (reported.target === "Avatar") {
        updateTag(REVIEWS_TAG);
        if (reported.authorReviewerId) {
          updateTag(reviewerTag(reported.authorReviewerId));
          updateTag("reviewers");
        }
      }
    }

    return result;
  });
}

// Одна форма на пользователя, действие выбирает нажатая кнопка (intent).
// reviewerId — привязанный профиль: после удаления пользователя в его шапке больше нет аккаунта.
export async function moderateUser(
  userId: string,
  reviewerId: string | null,
  _state: AdminActionState,
  form: FormData,
): Promise<AdminActionState> {
  const intent = form.get("intent");
  if (intent !== "roles" && intent !== "block" && intent !== "unblock" && intent !== "delete")
    return { error: (await actionDictionary()).adminMessages.unknownAction };

  const params = { params: { path: { id: userId } } };

  return run("/admin/users", "userFailed", async () => {
    const api = await userApi();

    switch (intent) {
      case "roles":
        return api.PUT("/api/users/{id}/roles", {
          ...params,
          body: form.getAll("role").map(Number).filter(Number.isInteger),
        });
      case "block":
        return api.POST("/api/users/{id}/block", params);
      case "unblock":
        return api.POST("/api/users/{id}/unblock", params);
      case "delete": {
        const result = await api.DELETE("/api/users/{id}", params);
        // Вместе с пользователем удалены его отзывы, а у каких они обзорщиков, здесь неизвестно: сбрасываются все.
        if (result.response.ok) {
          updateTag(REVIEWS_TAG);
          updateTag(userTag(userId));
          if (reviewerId) updateTag(reviewerTag(reviewerId));
        }

        return result;
      }
    }
  });
}

async function run(
  returnTo: string,
  fallback: "decisionFailed" | "userFailed",
  send: () => Promise<ApiResult>,
): Promise<AdminActionState> {
  const { common, adminMessages: t } = await actionDictionary();
  let result: ApiResult;
  try {
    result = await send();
  } catch {
    return { error: common.apiUnavailable };
  }

  // Токен истёк, или аккаунт модератора заблокировали.
  if (result.response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(returnTo)}`);

  // Проверяется статус, а не error: при ошибке с пустым телом openapi-fetch вернёт в error пустую строку.
  const message = result.response.ok ? null : problemMessage(result.error, t[fallback]);
  // Объяснение видно у самой строки: обновлённый список убрал бы его вместе с ней, и модератор решил бы, что всё удалось.
  if (message !== null && t.known[message]) return { error: t.known[message] };

  // Список обновляется и после ошибки: например, отзыв мог уже обработать другой модератор.
  refresh();

  if (result.response.status === 403) return { error: t.forbidden };
  if (message !== null) return { error: message };
}
