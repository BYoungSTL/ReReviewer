"use server";

import { redirect } from "next/navigation";
import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Заявка на новый материал обзорщика. Материал появится на странице обзорщика только после одобрения модератором,
// поэтому публичный кэш здесь не сбрасывается. После успеха форма очищается: можно предложить ещё один материал.

export type MaterialSuggestionValues = {
  title: string;
  url: string;
  gameId: string;
  format: string;
  publishedAt: string;
};

export type MaterialSuggestionState = {
  error?: string;
  success?: string;
  values?: MaterialSuggestionValues;
} | undefined;

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

export async function suggestMaterial(
  reviewerId: string,
  _state: MaterialSuggestionState,
  form: FormData,
): Promise<MaterialSuggestionState> {
  const values: MaterialSuggestionValues = {
    title: text(form, "title"),
    url: text(form, "url"),
    gameId: text(form, "gameId"),
    format: text(form, "format"),
    publishedAt: text(form, "publishedAt"),
  };
  const failure = (error: string) => ({ error, values });
  const dictionary = await actionDictionary();
  const t = dictionary.suggestMaterial;

  if (!values.title) return failure(t.titleMissing);
  if (!values.url) return failure(t.linkMissing);
  if (!values.gameId) return failure(t.gameMissing);

  let result: { error?: unknown; response: Response };
  try {
    const api = await userApi();
    // Модель запроса общая с ответом, поэтому здесь есть и поля, которые API заполняет сам.
    result = await api.POST("/api/materialsuggestions", {
      body: {
        id: null,
        reviewerId,
        gameId: values.gameId,
        title: values.title,
        url: values.url,
        format: values.format,
        publishedAt: values.publishedAt || null,
        reviewerName: null,
        gameTitle: null,
        userId: EMPTY_GUID,
        userName: null,
        status: null,
        createdAt: new Date().toISOString(),
        decidedAt: null,
        materialId: null,
      },
    });
  } catch {
    return failure(dictionary.common.apiUnavailable);
  }

  // Токен истёк, пока пользователь заполнял форму.
  if (result.response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(`/reviewers/${reviewerId}/materials/new`)}`);
  if (!result.response.ok) {
    const message = problemMessage(result.error, t.sendFailed);

    return failure(t.known[message] ?? message);
  }

  return { success: t.sent(values.title) };
}

const text = (form: FormData, name: string) =>
  String(form.get(name) ?? "").trim();
