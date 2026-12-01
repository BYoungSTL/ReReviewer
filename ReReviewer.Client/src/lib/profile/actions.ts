"use server";

import { updateTag } from "next/cache";
import { redirect } from "next/navigation";
import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { REVIEWS_TAG, reviewerTag, userTag } from "@/lib/api/public";
import type { ReviewerProfileViewModel } from "@/lib/api/schema";
import { saveToken } from "@/lib/auth/session";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Профиль обзорщика, который правит сам владелец подтверждённого аккаунта. Какой профиль менять, API решает
// по токену, поэтому Id из браузера здесь не нужен. Аккаунт и профиль — одно лицо: имя профиля — это и имя
// пользователя на сайте (в шапке и у его отзывов).

export type ReviewerProfileState = { error?: string; success?: string } | undefined;

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

export async function updateReviewerProfile(_state: ReviewerProfileState, form: FormData): Promise<ReviewerProfileState> {
  const dictionary = await actionDictionary();
  const t = dictionary.editProfile;
  const fullName = String(form.get("fullName") ?? "").trim();
  const about = String(form.get("about") ?? "").trim();
  const genreIds = form.getAll("genre").map(Number).filter(Number.isInteger);
  const links = form.getAll("link").map((link) => String(link).trim()).filter(Boolean);

  // Строки мест работы приходят параллельными списками; строки без выбранного издания пропускаются.
  const starts = form.getAll("outletStart");
  const ends = form.getAll("outletEnd");
  const outlets = form.getAll("outletId")
    .map((outletId, index) => ({
      outletId: String(outletId),
      startedAt: String(starts[index] ?? "") || null,
      endedAt: String(ends[index] ?? "") || null,
    }))
    .filter((outlet) => outlet.outletId);

  if (!fullName) return { error: t.nameMissing };
  if (genreIds.length === 0) return { error: t.genreMissing };

  const body: ReviewerProfileViewModel = {
    fullName,
    about: about || null,
    links,
    genres: genreIds.map((id) => ({ id, title: "" })),
    outlets: outlets.map((outlet) => ({ ...outlet, reviewerId: EMPTY_GUID, reviewerName: null, outletName: null })),
  };

  let result;
  try {
    const api = await userApi();
    result = await api.PUT("/api/users/me/reviewer", { body });
  } catch {
    return { error: dictionary.common.apiUnavailable };
  }

  // Токен истёк, пока обзорщик правил профиль. Введённое при этом пропадёт.
  if (result.response.status === 401) redirect("/login?returnTo=/settings");
  if (!result.response.ok || !result.data) {
    const message = problemMessage(result.error, t.saveFailed);

    return { error: t.known[message] ?? message };
  }

  // Профиль и список обзорщиков на главной (имя, жанры, издание) показывают новое сразу.
  if (result.data.id) updateTag(reviewerTag(result.data.id));
  updateTag("reviewers");
  await refreshIdentity();

  return { success: t.saved };
}

// Шапка берёт имя из токена, поэтому он перевыпускается. Под новым именем видны и отзывы владельца у других
// обзорщиков: у каких — здесь неизвестно, поэтому сбрасываются все отзывы. Переименования редки.
async function refreshIdentity() {
  updateTag(REVIEWS_TAG);

  try {
    const api = await userApi();
    const { data } = await api.POST("/api/auth/refresh");
    if (!data) return;

    await saveToken(data.token, data.expiresAt);
    if (data.user.id) updateTag(userTag(data.user.id));
  } catch {
    // Профиль уже сохранён, а шапка покажет новое имя после следующего входа.
  }
}
