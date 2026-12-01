import { lang } from "next/root-params";
import { toLocale, type Locale } from "./config";
import { getDictionary } from "./dictionaries";

// Язык страницы — корневой параметр [lang] (next/root-params): он известен при сборке, поэтому его можно читать
// в любом серверном компоненте, в том числе вне Suspense, и статическая оболочка собирается на каждом языке.
// Незнакомый язык корневой layout уже превратил в 404. В Server Action корневых параметров нет — см. action-locale.ts.
export async function pageLocale(): Promise<Locale> {
  return toLocale(await lang());
}

export async function pageDictionary() {
  return getDictionary(await pageLocale());
}
