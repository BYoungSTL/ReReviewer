"use server";

import { redirect } from "next/navigation";
import { publicApi } from "@/lib/api/client";
import { problemMessage } from "@/lib/api/errors";
import { actionDictionary } from "@/lib/i18n/action-locale";
import { clearToken, saveToken } from "./session";

// Вход и регистрация — только здесь, на сервере: ответ API с токеном не должен попасть в браузер.
// Server Actions сами защищены от CSRF: Next.js сверяет заголовок Origin с адресом сайта.

export type AuthFormState = {
  error?: string;
  values?: Record<string, string>;
} | undefined;

export async function login(_state: AuthFormState, form: FormData): Promise<AuthFormState> {
  const email = field(form, "email");

  const error = await signIn(email, field(form, "password"));
  if (error) return { error, values: { email } };

  redirect(returnPath(form));
}

export async function register(_state: AuthFormState, form: FormData): Promise<AuthFormState> {
  const name = field(form, "name");
  const email = field(form, "email");
  const password = field(form, "password");
  const t = await actionDictionary();

  try {
    const { error } = await publicApi.POST("/api/auth/register", { body: { name, email, password } });
    if (error) {
      const message = problemMessage(error, t.authMessages.registerFailed);

      return { error: t.authMessages.known[message] ?? message, values: { name, email } };
    }
  } catch {
    return { error: t.common.apiUnavailable, values: { name, email } };
  }

  // Регистрация токен не выдаёт, поэтому сразу входим.
  const error = await signIn(email, password);
  if (error) return { error, values: { name, email } };

  redirect(returnPath(form));
}

// Без redirect: после выхода страницу полностью загружает заново LogoutButton (components/logout-button.tsx).
export async function logout() {
  await clearToken();
}

async function signIn(email: string, password: string): Promise<string | undefined> {
  const t = await actionDictionary();

  try {
    const { data, error, response } = await publicApi.POST("/api/auth/login", { body: { email, password } });
    if (response.status === 401) return t.authMessages.wrongCredentials;
    // API сообщает о блокировке только при верном пароле.
    if (response.status === 403) return t.authMessages.blocked;
    if (!data) return problemMessage(error, t.authMessages.loginFailed);

    await saveToken(data.token, data.expiresAt);
  } catch {
    return t.common.apiUnavailable;
  }
}

const field = (form: FormData, name: string) =>
  String(form.get(name) ?? "").trim();

// Условный адрес сайта: с ним путь разбирается так же, как его разберёт браузер.
const SITE_ORIGIN = "http://rereviewer.invalid";

// Только путь этого сайта: иначе ссылка /login?returnTo=https://evil.example уводила бы после входа на чужой сайт.
// Сравнивать строку с «//» мало: браузер выбрасывает из адреса табуляцию и переводы строк и читает «\» как «/»,
// поэтому «/\t/evil.example» тоже ведёт на чужой сайт. Путь разбирается целиком, и дальше идёт уже разобранный.
function returnPath(form: FormData) {
  const path = field(form, "returnTo");
  if (!path.startsWith("/")) return "/";

  try {
    const url = new URL(path, SITE_ORIGIN);

    return url.origin === SITE_ORIGIN ? `${url.pathname}${url.search}${url.hash}` : "/";
  } catch {
    return "/";
  }
}
