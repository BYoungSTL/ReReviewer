import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { ReviewCard } from "@/components/review-card";
import { moderateReview } from "@/lib/admin/actions";
import { failed, userApi } from "@/lib/api/client";
import { formatDate } from "@/lib/format";
import { pageDictionary, pageLocale } from "@/lib/i18n/server";
import { DecisionForm } from "../decision-form";
import { NoAccess } from "../no-access";
import { Pager, pageParam } from "../pager";

export async function generateMetadata(): Promise<Metadata> {
  return { title: (await pageDictionary()).admin.tabs.reviews };
}

const PAGE_SIZE = 20;

export default async function ReviewModerationPage({ searchParams }: PageProps<"/[lang]/admin/reviews">) {
  const t = await pageDictionary();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{t.loading.queue}</p>}>
      <Queue searchParams={searchParams} />
    </Suspense>
  );
}

// Очередь — отзывы со статусом «На модерации», первым идёт тот, что ждёт дольше всех (с создания или последней правки).
async function Queue({ searchParams }: Pick<PageProps<"/[lang]/admin/reviews">, "searchParams">) {
  const page = pageParam((await searchParams).page);
  const locale = await pageLocale();
  const t = (await pageDictionary()).admin;

  const api = await userApi();
  const { data, response } = await api.GET("/api/reviews/moderation", { params: { query: { page, pageSize: PAGE_SIZE } } });
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены и заблокированные аккаунты.
  if (response.status === 401) redirect("/login?returnTo=/admin/reviews");
  if (response.status === 403) return <NoAccess />;
  const queue = data ?? failed(response);

  if (queue.totalCount === 0)
    return <p className="text-muted-foreground">{t.reviews.empty}</p>;

  return (
    <div className="flex flex-col gap-4">
      <p className="text-muted-foreground">{t.reviews.intro(queue.totalCount)}</p>
      {queue.items.length === 0 && <p className="text-muted-foreground">{t.reviews.pageEmpty}</p>}
      {queue.items.map((review) => (
        <ReviewCard
          key={review.id}
          review={review}
          showReviewer
          locale={locale}
          meta={<>
            {t.reviews.author(review.userName ?? "")}
            {review.updatedAt && <> · {t.reviews.edited(formatDate(review.updatedAt, locale))}</>}
          </>}
        >
          <DecisionForm action={moderateReview.bind(null, review.id ?? "", review.reviewerId, review.userId)} />
        </ReviewCard>
      ))}
      <Pager basePath="/admin/reviews" page={queue.page} totalPages={queue.totalPages} />
    </div>
  );
}
