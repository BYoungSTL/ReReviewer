import { cn } from "cn";
import { ChevronLeft, Pencil } from "lucide-react";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { NewsCover } from "@/components/news-cover";
import { buttonVariants } from "@/components/ui/button";
import { getNewsArticle, isGuid } from "@/lib/api/public";
import type { NewsArticleViewModel } from "@/lib/api/schema";
import { isStaff } from "@/lib/auth/roles";
import { getCurrentUser } from "@/lib/auth/session";
import { formatDate } from "@/lib/format";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { pageLocale } from "@/lib/i18n/server";
import { excerpt, localNews, newsCoverUrl, paragraphs } from "@/lib/news/content";
import { DeleteNewsButton } from "./delete-news-button";

// Заголовок, отрывок и обложка — в метатегах и Open Graph, чтобы ссылка в Telegram или Discord разворачивалась
// в карточку. Новость кэшируется (lib/api/public.ts), поэтому generateMetadata и страница не запрашивают API дважды.
export async function generateMetadata({ params }: PageProps<"/[lang]/news/[id]">): Promise<Metadata> {
  const { id } = await params;
  const locale = await pageLocale();
  const article = isGuid(id) ? await getNewsArticle(id) : null;
  if (!article) return { title: getDictionary(locale).news.notFound };

  const { title, text } = localNews(article, locale);
  const description = excerpt(text, 160);
  const cover = newsCoverUrl(article.id, article.coverUpdatedAt);

  return {
    title,
    description,
    openGraph: {
      title,
      description,
      type: "article",
      publishedTime: article.createdAt,
      modifiedTime: article.updatedAt ?? undefined,
      images: cover ? [cover] : undefined,
    },
  };
}

export default async function NewsArticlePage({ params }: PageProps<"/[lang]/news/[id]">) {
  const locale = await pageLocale();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{getDictionary(locale).loading.article}</p>}>
      <Article locale={locale} params={params} />
    </Suspense>
  );
}

async function Article({ locale, params }: { locale: Locale } & Pick<PageProps<"/[lang]/news/[id]">, "params">) {
  const t = getDictionary(locale).news;
  const { id } = await params;
  if (!isGuid(id)) notFound();

  const article = await getNewsArticle(id);
  if (!article) notFound();
  const { title, text, lang } = localNews(article, locale);
  const cover = newsCoverUrl(article.id, article.coverUpdatedAt);

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Link href="/news" className="inline-flex min-h-11 items-center gap-1.5 self-start font-semibold text-muted-foreground hover:text-foreground">
        <ChevronLeft aria-hidden="true" className="size-4" />
        {t.all}
      </Link>

      {/* Без перевода на английском сайте — русская новость: lang подсказывает это программам чтения с экрана. */}
      <article lang={lang === locale ? undefined : lang} className="flex flex-col gap-6">
        <header className="flex flex-col gap-3">
          <p className="text-sm text-muted-foreground">
            <time dateTime={article.createdAt}>{formatDate(article.createdAt, locale)}</time>
            {article.updatedAt && formatDate(article.updatedAt, locale) !== formatDate(article.createdAt, locale) && (
              <> · <time dateTime={article.updatedAt}>{t.updated(formatDate(article.updatedAt, locale))}</time></>
            )}
          </p>
          <h1 className="text-3xl leading-tight font-bold break-words sm:text-4xl">{title}</h1>
        </header>
        <Suspense fallback={null}>
          <StaffActions article={article} locale={locale} />
        </Suspense>
        {cover && <NewsCover src={cover} className="aspect-video w-full rounded-3xl bg-secondary object-cover" />}
        <div className="flex flex-col gap-4 text-lg leading-relaxed text-foreground/90">
          {paragraphs(text).map((paragraph, index) => (
            <p key={index} className="break-words whitespace-pre-line">{paragraph}</p>
          ))}
        </div>
      </article>
    </div>
  );
}

// Только интерфейс: изменять и удалять может только персонал, это проверяет API.
async function StaffActions({ article, locale }: { article: NewsArticleViewModel; locale: Locale }) {
  if (!isStaff(await getCurrentUser())) return null;

  const t = getDictionary(locale).news;

  return (
    <div className="flex flex-wrap items-center gap-2">
      <Link href={`/news/${article.id}/edit`} className={cn(buttonVariants({ variant: "outline" }), "gap-2")}>
        <Pencil aria-hidden="true" className="size-4" />
        {t.edit}
      </Link>
      <DeleteNewsButton id={article.id} />
    </div>
  );
}
