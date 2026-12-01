"use server";

import { refresh } from "next/cache";
import { redirect } from "next/navigation";
import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Номинация обзорщика на знак со страницы обзорщика. Одна форма на все знаки: нажатая кнопка передаёт
// nominate=<Id знака> (номинировать) или withdraw=<Id знака> (отозвать свою номинацию). Число номинаций видят
// только модераторы, поэтому публичный кэш страницы не сбрасывается — только перерисовывается состояние кнопок.

export type NominationState = { error: string } | undefined;

export async function toggleNomination(reviewerId: string, _state: NominationState, form: FormData): Promise<NominationState> {
  const t = await actionDictionary();
  const intent = form.has("nominate") ? "nominate" : form.has("withdraw") ? "withdraw" : null;
  const badgeId = intent ? Number(form.get(intent)) : Number.NaN;
  if (!intent || !Number.isInteger(badgeId) || badgeId <= 0) return { error: t.nominations.unknownBadge };

  let result: { error?: unknown; response: Response };
  try {
    const api = await userApi();
    result = intent === "nominate"
      ? await api.POST("/api/nominations", { body: { reviewerId, badgeId } })
      : await api.DELETE("/api/nominations/{reviewerId}/{badgeId}", { params: { path: { reviewerId, badgeId } } });
  } catch {
    return { error: t.common.apiUnavailable };
  }

  // Токен истёк, пока страница была открыта.
  if (result.response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(`/reviewers/${reviewerId}`)}`);

  // Кнопки показывают состояние после ответа, в том числе после ошибки: например, знак могли только что выдать.
  refresh();

  if (!result.response.ok) {
    const message = problemMessage(result.error, t.nominations.saveFailed);

    return { error: t.nominations.known[message] ?? message };
  }
}
