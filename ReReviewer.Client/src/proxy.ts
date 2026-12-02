import { NextResponse, type NextRequest } from "next/server";
import { TOKEN_COOKIE } from "@/lib/auth/cookie";
import { isLocale, LOCALE_COOKIE, LOCALE_COOKIE_OPTIONS, toLocale } from "@/lib/i18n/config";

// Страницы для вошедших: без cookie с токеном они сразу уводят на вход. Это только удобство, не защита:
// просроченный токен эта проверка пропустит, на него ответит 401 API, и страница уведёт на вход.
const SIGNED_IN_ONLY = [
  /^\/me(\/|$)/,
  /^\/settings$/,
  /^\/reviewers\/new$/,
  /^\/reviewers\/[^/]+\/(review|claim|edit|materials\/new)$/,
  /^\/reviews\/[^/]+\/edit$/,
  /^\/admin(\/|$)/,
  /^\/news\/(new|[^/]+\/edit)$/,
];

// Адреса страниц одинаковы на всех языках, а язык — в cookie: запрос переписывается на /ru/... или /en/...
// (сегмент app/[lang]). Адрес с префиксом языка (/en/reviewers/...) — ссылка на эту версию: язык запоминается,
// и браузер уходит на тот же адрес без префикса.
export function proxy(request: NextRequest) {
  const { pathname, search } = request.nextUrl;

  const [, first, ...rest] = pathname.split("/");
  if (isLocale(first)) {
    // Слэши в начале остатка убираются: «/en//host» иначе стал бы адресом «//host», то есть чужим сайтом.
    // Сейчас такие адреса ещё до proxy нормализует сам Next.js, но полагаться на это не стоит.
    const path = rest.join("/").replace(/^\/+/, "");
    const response = NextResponse.redirect(new URL(`/${path}${search}`, request.url));
    response.cookies.set(LOCALE_COOKIE, first, LOCALE_COOKIE_OPTIONS);

    return response;
  }

  if (!request.cookies.has(TOKEN_COOKIE) && SIGNED_IN_ONLY.some((pattern) => pattern.test(pathname))) {
    const login = new URL("/login", request.url);
    login.searchParams.set("returnTo", pathname + search);

    return NextResponse.redirect(login);
  }

  const locale = toLocale(request.cookies.get(LOCALE_COOKIE)?.value);

  return NextResponse.rewrite(new URL(`/${locale}${pathname === "/" ? "" : pathname}${search}`, request.url));
}

// Все страницы, кроме BFF-прокси /api, служебных файлов Next.js и файлов с расширением (favicon.ico и т. п.).
export const config = {
  matcher: ["/((?!api|_next|.*\\..*).*)"],
};
