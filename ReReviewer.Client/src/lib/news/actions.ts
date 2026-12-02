"use server";

import { updateTag } from "next/cache";
import { redirect } from "next/navigation";
import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { isGuid, NEWS_TAG, newsTag } from "@/lib/api/public";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Публикация, правка и удаление новости. Права проверяет API (администраторы и модераторы), здесь — только
// понятные сообщения до запроса. После сохранения сбрасываются кэш списка и самой новости, и страница переходит к ней.

export type NewsFormState = { error?: string } | undefined;

// Форма уже уменьшила картинку (news-form.tsx), а у Server Action предел тела запроса — 1 МБ вместе с текстами.
const MAX_COVER_BYTES = 800 * 1024;
const COVER_TOO_LARGE = "Cover must be at most 1024 KB.";

// id = null — новая новость.
export async function saveNews(id: string | null, _state: NewsFormState, form: FormData): Promise<NewsFormState> {
  const dictionary = await actionDictionary();
  const t = dictionary.newsMessages;
  if (id !== null && !isGuid(id)) return { error: t.saveFailed };

  const title = text(form, "title");
  const body = text(form, "text");
  const titleEn = text(form, "titleEn");
  const textEn = text(form, "textEn");
  if (!title) return { error: t.titleMissing };
  if (!body) return { error: t.textMissing };
  if (!titleEn !== !textEn) return { error: t.englishTogether };

  const data = new FormData();
  data.append("title", title);
  data.append("text", body);
  if (titleEn) {
    data.append("titleEn", titleEn);
    data.append("textEn", textEn);
  }

  const cover = form.get("cover");
  if (cover instanceof File && cover.size > 0) {
    if (cover.size > MAX_COVER_BYTES) return { error: t.known[COVER_TOO_LARGE] ?? COVER_TOO_LARGE };
    data.append("cover", cover, cover.name || "cover");
  } else if (id !== null && form.get("removeCover") === "true")
    data.append("removeCover", "true");

  let result: { data?: { id: string }; error?: unknown; response: Response };
  try {
    const api = await userApi();
    // Тело — FormData: openapi-fetch отправит его как есть, с границей multipart.
    result = id === null
      ? await api.POST("/api/news", { body: data as never })
      : await api.PUT("/api/news/{id}", { params: { path: { id } }, body: data as never });
  } catch {
    return { error: dictionary.common.apiUnavailable };
  }

  // Токен истёк, пока заполняли форму.
  if (result.response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(id === null ? "/news/new" : `/news/${id}/edit`)}`);
  if (result.response.status === 403) return { error: t.noAccess };
  if (!result.response.ok || !result.data) {
    const message = problemMessage(result.error, t.saveFailed);

    return { error: t.known[message] ?? message };
  }

  updateTag(NEWS_TAG);
  updateTag(newsTag(result.data.id));
  redirect(`/news/${result.data.id}`);
}

// Для useActionState: прежнее состояние не нужно, поэтому параметра для него нет.
export async function deleteNews(id: string): Promise<NewsFormState> {
  const dictionary = await actionDictionary();
  const t = dictionary.newsMessages;
  if (!isGuid(id)) return { error: t.deleteFailed };

  let response: Response;
  let error: unknown;
  try {
    const api = await userApi();
    ({ response, error } = await api.DELETE("/api/news/{id}", { params: { path: { id } } }));
  } catch {
    return { error: dictionary.common.apiUnavailable };
  }

  if (response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(`/news/${id}`)}`);
  if (response.status === 403) return { error: t.noAccess };
  // Новость уже удалил кто-то другой — результат тот же.
  if (!response.ok && response.status !== 404) {
    const message = problemMessage(error, t.deleteFailed);

    return { error: t.known[message] ?? message };
  }

  updateTag(NEWS_TAG);
  updateTag(newsTag(id));
  redirect("/news");
}

const text = (form: FormData, name: string) =>
  String(form.get(name) ?? "").trim();
