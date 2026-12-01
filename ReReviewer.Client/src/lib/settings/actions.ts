"use server";

import { updateTag } from "next/cache";
import { redirect } from "next/navigation";
import { userApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { reviewerTag, userTag } from "@/lib/api/public";
import { saveToken } from "@/lib/auth/session";
import { actionDictionary } from "@/lib/i18n/action-locale";

// Настройки своего профиля. Каждое изменение API подтверждает новым токеном: в нём имя, почта и версия аватарки,
// которые показывает шапка. Токен сохраняется в cookie, и Next.js сам перерисовывает страницу.
// Имя и аватарка видны и на публичной странице пользователя, поэтому сбрасывается и её кэш. У аккаунта, привязанного
// к профилю обзорщика, аватарка — это аватарка профиля: сбрасываются и профиль, и список обзорщиков на главной.

export type SettingsState = {
  error?: string;
  success?: string;
  values?: Record<string, string>;
} | undefined;

const MAX_AVATAR_BYTES = 512 * 1024;
const MIN_PASSWORD_LENGTH = 8;

// Сообщения API, которые здесь проверяются и до запроса: перевод берётся из словаря по тому же тексту.
const PASSWORD_TOO_SHORT = `Password must be at least ${MIN_PASSWORD_LENGTH} characters long.`;
const AVATAR_TOO_LARGE = "Avatar must be at most 512 KB.";

export async function updateProfile(_state: SettingsState, form: FormData): Promise<SettingsState> {
  const name = text(form, "name");
  const email = text(form, "email");
  const values = { name, email };
  const t = (await actionDictionary()).settingsMessages;

  const error = await send(t.profileFailed, async (api) =>
    api.PUT("/api/users/me", { body: { name, email, currentPassword: String(form.get("currentPassword") ?? "") || null } }));

  return error ? { error, values } : { success: t.profileSaved };
}

export async function changePassword(_state: SettingsState, form: FormData): Promise<SettingsState> {
  const currentPassword = String(form.get("currentPassword") ?? "");
  const newPassword = String(form.get("newPassword") ?? "");
  const t = (await actionDictionary()).settingsMessages;

  if (newPassword !== String(form.get("repeatPassword") ?? "")) return { error: t.passwordsMismatch };
  if (newPassword.length < MIN_PASSWORD_LENGTH) return { error: t.known[PASSWORD_TOO_SHORT] ?? PASSWORD_TOO_SHORT };

  const error = await send(t.passwordFailed, async (api) =>
    api.PUT("/api/users/me/password", { body: { currentPassword, newPassword } }));

  return error ? { error } : { success: t.passwordChanged };
}

// Картинку уже уменьшила до 256×256 страница настроек, поэтому здесь только проверка размера.
export async function uploadAvatar(_state: SettingsState, form: FormData): Promise<SettingsState> {
  const file = form.get("avatar");
  const t = (await actionDictionary()).settingsMessages;
  if (!(file instanceof File) || file.size === 0) return { error: t.chooseImage };
  if (file.size > MAX_AVATAR_BYTES) return { error: t.known[AVATAR_TOO_LARGE] ?? AVATAR_TOO_LARGE };

  const body = new FormData();
  body.append("file", file, file.name || "avatar");

  const error = await send(t.avatarFailed, async (api) =>
    // Тело — FormData: openapi-fetch отправит его как есть, с границей multipart.
    api.PUT("/api/users/me/avatar", { body: body as never }));

  return error ? { error } : { success: t.avatarSaved };
}

export async function removeAvatar(): Promise<SettingsState> {
  const t = (await actionDictionary()).settingsMessages;
  const error = await send(t.removeFailed, async (api) => api.DELETE("/api/users/me/avatar"));

  return error ? { error } : { success: t.avatarRemoved };
}

type TokenResult = {
  data?: { token: string; expiresAt: string; user: { id: string | null; reviewerId: string | null } };
  error?: unknown;
  response: Response;
};

// Возвращает текст ошибки или undefined при успехе. redirect — вне try: он работает через исключение.
async function send(fallback: string, request: (api: Awaited<ReturnType<typeof userApi>>) => Promise<TokenResult>) {
  const t = await actionDictionary();
  let result: TokenResult;
  try {
    result = await request(await userApi());
  } catch {
    return t.common.apiUnavailable;
  }

  // Токен истёк или был выдан до смены пароля на другом устройстве.
  if (result.response.status === 401) redirect("/login?returnTo=/settings");
  if (!result.response.ok || !result.data) {
    const message = problemMessage(result.error, fallback);

    return t.settingsMessages.known[message] ?? message;
  }

  await saveToken(result.data.token, result.data.expiresAt);
  if (result.data.user.id) updateTag(userTag(result.data.user.id));
  if (result.data.user.reviewerId) {
    updateTag(reviewerTag(result.data.user.reviewerId));
    updateTag("reviewers");
  }
}

const text = (form: FormData, name: string) =>
  String(form.get(name) ?? "").trim();
