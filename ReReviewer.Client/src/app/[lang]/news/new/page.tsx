import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { connection } from "next/server";
import { Suspense } from "react";
import { isStaff } from "@/lib/auth/roles";
import { getCurrentUser } from "@/lib/auth/session";
import { pageDictionary } from "@/lib/i18n/server";
import { NoAccess } from "../../admin/no-access";
import { NewsForm } from "../news-form";

export async function generateMetadata(): Promise<Metadata> {
  return {
    title: (await pageDictionary()).newsForm.addTitle,
    robots: { index: false },
  };
}

export default async function NewNewsPage() {
  const t = await pageDictionary();

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <h1 className="text-3xl leading-tight font-bold">{t.newsForm.addTitle}</h1>
      <Suspense fallback={<p className="text-muted-foreground">{t.loading.form}</p>}>
        <NewNews />
      </Suspense>
    </div>
  );
}

// Гостей без cookie proxy.ts уводит на вход. Роль — из токена, это только интерфейс: права проверяет API.
async function NewNews() {
  const user = await getCurrentUser();
  if (!user) redirect("/login?returnTo=/news/new");
  if (!isStaff(user)) return <NoAccess />;

  const t = (await pageDictionary()).newsForm;

  // Новый key на каждый заход: Next.js хранит покинутую страницу скрытой вместе с полями, и без него
  // после публикации здесь остался бы текст прошлой новости. connection() — случайное значение только во время запроса.
  await connection();

  return (
    <>
      <p className="-mt-3 text-muted-foreground">{t.intro}</p>
      <NewsForm key={crypto.randomUUID()} article={null} />
    </>
  );
}
