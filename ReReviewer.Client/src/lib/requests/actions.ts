"use server";

import { redirect } from "next/navigation";
import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Заявки, которые рассматривают модераторы: новый обзорщик и привязка профиля к своему аккаунту.
// Значения формы возвращаются при ошибке: после Server Action React сбрасывает поля к значениям по умолчанию.

export type SuggestFormValues = {
  fullName: string;
  note: string;
  genreIds: string[];
  isSelf: boolean;
};

export type SuggestFormState = { error: string; values: SuggestFormValues } | undefined;

export type ClaimFormState = { error: string; values: { note: string; reviewerId: string } } | undefined;

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

export async function suggestReviewer(_state: SuggestFormState, form: FormData): Promise<SuggestFormState> {
  const values: SuggestFormValues = {
    fullName: text(form, "fullName"),
    note: text(form, "note"),
    genreIds: form.getAll("genre").map(String),
    isSelf: form.get("isSelf") === "on",
  };
  const failure = (error: string) => ({ error, values });

  const t = (await actionDictionary()).requestMessages;

  if (!values.fullName) return failure(t.nameMissing);
  if (values.genreIds.length === 0) return failure(t.genreMissing);

  const error = await submit("/reviewers/new", t.sendFailed, async () => {
    const api = await userApi();

    // Модель запроса общая с ответом, поэтому здесь есть и поля, которые API заполняет сам.
    return api.POST("/api/suggestions", {
      body: {
        id: null,
        fullName: values.fullName,
        note: values.note || null,
        isSelf: values.isSelf,
        genres: values.genreIds.map((id) => ({ id: Number(id), title: "" })),
        userId: EMPTY_GUID,
        userName: null,
        status: null,
        createdAt: new Date().toISOString(),
        decidedAt: null,
        reviewerId: null,
      },
    });
  });
  if (error) return failure(error);

  redirect("/me?request=suggestion");
}

// Из настроек: профиль выбирают в списке, а не открывают со страницы обзорщика.
export async function claimSelectedReviewer(state: ClaimFormState, form: FormData): Promise<ClaimFormState> {
  const reviewerId = text(form, "reviewerId");
  const t = (await actionDictionary()).claimMessages;
  if (!reviewerId) return { error: t.chooseProfile, values: { note: text(form, "note"), reviewerId } };

  return claimReviewer(reviewerId, state, form);
}

export async function claimReviewer(reviewerId: string, _state: ClaimFormState, form: FormData): Promise<ClaimFormState> {
  const values = { note: text(form, "note"), reviewerId };
  const failure = (error: string) => ({ error, values });
  const t = (await actionDictionary()).claimMessages;

  if (!values.note) return failure(t.noteMissing);

  const error = await submit(`/reviewers/${reviewerId}/claim`, t.sendFailed, async () => {
    const api = await userApi();

    return api.POST("/api/claims", {
      body: {
        id: null,
        reviewerId,
        note: values.note,
        reviewerName: null,
        userId: EMPTY_GUID,
        userName: null,
        status: null,
        createdAt: new Date().toISOString(),
        decidedAt: null,
      },
    });
  });
  if (error) return failure(error);

  redirect("/me?request=claim");
}

// Возвращает текст ошибки или undefined при успехе. redirect — вне try: он работает через исключение.
async function submit(formPath: string, fallback: string, send: () => Promise<{ error?: unknown; response: Response }>) {
  const t = await actionDictionary();
  let result: { error?: unknown; response: Response };
  try {
    result = await send();
  } catch {
    return t.common.apiUnavailable;
  }

  // Токен истёк, пока пользователь заполнял форму.
  if (result.response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(formPath)}`);
  // Проверяется статус, а не error: при ошибке с пустым телом openapi-fetch вернёт в error пустую строку.
  if (result.response.ok) return undefined;

  const message = problemMessage(result.error, fallback);

  return t.requestMessages.known[message] ?? message;
}

const text = (form: FormData, name: string) =>
  String(form.get(name) ?? "").trim();
