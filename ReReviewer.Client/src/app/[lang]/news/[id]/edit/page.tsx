import type { Metadata } from "next";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { getNewsArticle, isGuid } from "@/lib/api/public";
import { isStaff } from "@/lib/auth/roles";
import { getCurrentUser } from "@/lib/auth/session";
import { pageDictionary } from "@/lib/i18n/server";
import { newsCoverUrl } from "@/lib/news/content";
import { NoAccess } from "../../../admin/no-access";
import { NewsForm } from "../../news-form";

export async function generateMetadata(): Promise<Metadata> {
  return {
    title: (await pageDictionary()).newsForm.editTitle,
    robots: { index: false },
  };
}

export default async function EditNewsPage({ params }: PageProps<"/[lang]/news/[id]/edit">) {
  const t = await pageDictionary();

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Suspense fallback={<p className="text-muted-foreground">{t.loading.form}</p>}>
        <EditNews params={params} />
      </Suspense>
    </div>
  );
}

// Гостей без cookie proxy.ts уводит на вход. Роль — из токена, это только интерфейс: права проверяет API.
async function EditNews({ params }: Pick<PageProps<"/[lang]/news/[id]/edit">, "params">) {
  const { id } = await params;
  if (!isGuid(id)) notFound();

  const t = (await pageDictionary()).newsForm;
  const user = await getCurrentUser();
  if (!user) redirect(`/login?returnTo=${encodeURIComponent(`/news/${id}/edit`)}`);

  const article = await getNewsArticle(id);
  if (!article) notFound();

  return (
    <>
      <div className="flex flex-col gap-2">
        <h1 className="text-3xl leading-tight font-bold">{t.editTitle}</h1>
        <p className="text-muted-foreground">
          <Link href={`/news/${id}`} className="underline underline-offset-4">{article.title}</Link>
        </p>
      </div>
      {isStaff(user) ? (
        // Новость изменилась — форма создаётся заново: иначе в скрытой (Activity) странице остались бы старые поля,
        // и следующее сохранение затёрло бы правку.
        <NewsForm
          key={article.updatedAt ?? article.createdAt}
          article={{
            id: article.id,
            title: article.title,
            titleEn: article.titleEn,
            text: article.text,
            textEn: article.textEn,
            coverUrl: newsCoverUrl(article.id, article.coverUpdatedAt),
          }}
        />
      ) : <NoAccess />}
    </>
  );
}
