import "server-only";
import { cookies } from "next/headers";
import { LOCALE_COOKIE, toLocale } from "./config";
import { getDictionary } from "./dictionaries";

// Server Action корневых параметров не видит (next/root-params там недоступен), а сообщения об ошибках нужны
// на языке посетителя. Он в cookie: по ней же proxy.ts выбрал язык страницы, с которой пришла форма.
export async function actionDictionary() {
  return getDictionary(toLocale((await cookies()).get(LOCALE_COOKIE)?.value));
}
