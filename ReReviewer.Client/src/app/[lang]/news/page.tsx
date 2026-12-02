import { cn } from "cn";
import { Plus } from "lucide-react";
import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { NewsCover } from "@/components/news-cover";
import { buttonVariants } from "@/components/ui/button";
import { getNews } from "@/lib/api/public";
import { isStaff } from "@/lib/auth/roles";
import { getCurrentUser } from "@/lib/auth/session";
import { formatDate } from "@/lib/format";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { pageLocale } from "@/lib/i18n/server";
import { excerpt, localNews, newsCoverUrl } from "@/lib/news/content";
import { Pager, pageParam } from "../admin/pager";

export async function generateMetadata(): Promise<Metadata> {
  const t = getDictionary(await pageLocale()).news;

  return {
    title: t.title,
    description: t.metaDescription,
    openGraph: { title: t.title, description: t.metaDescription },
  };
}

// Новости сайта, новые сверху, по десять на странице (?page=). Заголовок страницы — в статической оболочке,
// кнопка «Добавить новость» видна только персоналу и читает cookie, поэтому приходит отдельно.
export default async function NewsPage({ searchParams }: PageProps<"/[lang]/news">) {
  const locale = await pageLocale();
  const t = getDictionary(locale);

  return (
    <div className="flex flex-col gap-7">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="flex flex-col gap-2">
          <h1 className="text-3xl leading-tight font-bold sm:text-4xl">{t.news.title}</h1>
          <p className="text-secondary-foreground/85">{t.news.intro}</p>
        </div>
        <Suspense fallback={null}>
          <AddNews locale={locale} />
        </Suspense>
      </div>
      <Suspense fallback={<p className="text-muted-foreground">{t.loading.news}</p>}>
        <NewsList locale={locale} searchParams={searchParams} />
      </Suspense>
    </div>
  );
}

// Только интерфейс: публиковать может только персонал, это проверяет API.
async function AddNews({ locale }: { locale: Locale }) {
  if (!isStaff(await getCurrentUser())) return null;

  return (
    <Link href="/news/new" className={cn(buttonVariants({ size: "lg" }), "h-11 gap-2 px-5 font-bold")}>
      <Plus aria-hidden="true" className="size-4" />
      {getDictionary(locale).news.add}
    </Link>
  );
}

async function NewsList({ locale, searchParams }: { locale: Locale } & Pick<PageProps<"/[lang]/news">, "searchParams">) {
  const t = getDictionary(locale).news;
  const news = await getNews(pageParam((await searchParams).page));

  if (news.totalCount === 0)
    return <p className="text-muted-foreground">{t.empty}</p>;

  return (
    <div className="flex flex-col gap-4">
      {news.items.length === 0 && <p className="text-muted-foreground">{t.pageEmpty}</p>}
      {news.items.map((article, index) => {
        const { title, text, lang } = localNews(article, locale);
        const cover = newsCoverUrl(article.id, article.coverUpdatedAt);

        return (
          // Ссылка растянута на всю карточку (after:inset-0), а в дереве доступности она одна — заголовок.
          <article
            key={article.id}
            lang={lang === locale ? undefined : lang}
            className="relative flex flex-col gap-4 rounded-3xl border bg-card p-4 transition-colors hover:border-primary/60 sm:flex-row sm:p-5"
          >
            {cover && (
              <NewsCover
                src={cover}
                lazy={index > 1}
                className="aspect-video w-full shrink-0 rounded-2xl bg-secondary object-cover sm:w-56"
              />
            )}
            <div className="flex min-w-0 flex-col gap-2 sm:py-1">
              <time dateTime={article.createdAt} className="text-sm text-muted-foreground">{formatDate(article.createdAt, locale)}</time>
              <h2 className="text-xl leading-snug font-bold break-words">
                <Link href={`/news/${article.id}`} className="after:absolute after:inset-0 after:rounded-3xl hover:underline">
                  {title}
                </Link>
              </h2>
              <p className="break-words text-foreground/85">{excerpt(text, 240)}</p>
            </div>
          </article>
        );
      })}
      <Pager basePath="/news" page={news.page} totalPages={news.totalPages} />
    </div>
  );
}
