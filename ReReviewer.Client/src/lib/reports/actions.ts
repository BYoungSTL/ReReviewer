"use server";

import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { isGuid } from "@/lib/api/public";
import type { ActionResult } from "@/lib/discussion/types";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Жалоба на отзыв, комментарий или аватарку. Вызывается из обработчика, поэтому при истёкшем токене не redirect,
// а signIn: на вход уводит компонент. Что можно обжаловать и с какой причиной, проверяет API.
export async function sendReport(target: string, targetId: string, reason: string, text: string): Promise<ActionResult<true>> {
  const { common, discussion, reports: t } = await actionDictionary();
  const failure = (error: string, signIn = false) => ({ ok: false as const, error, signIn });
  // Server Action может вызвать кто угодно с чем угодно.
  if (![target, targetId, reason, text].every((value) => typeof value === "string") || !isGuid(targetId)) return failure(t.failed);

  let result: { error?: unknown; response: Response };
  try {
    const api = await userApi();
    result = await api.POST("/api/reports", { body: { target, targetId, reason, text: text.trim() || null } });
  } catch {
    return failure(common.apiUnavailable);
  }

  if (result.response.status === 401) return failure(discussion.signInAgain, true);
  if (!result.response.ok) {
    const message = problemMessage(result.error, t.failed);

    return failure(t.known[message] ?? message);
  }

  return { ok: true, data: true };
}
