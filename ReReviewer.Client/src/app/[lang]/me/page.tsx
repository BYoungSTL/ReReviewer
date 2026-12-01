import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { ReviewCard } from "@/components/review-card";
import { ReviewDiscussion } from "@/components/review-discussion";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { failed, userApi } from "@/lib/api/client";
import { getReactions } from "@/lib/discussion/server";
import { formatDate, requestStatusLabel } from "@/lib/format";
import { pageDictionary, pageLocale } from "@/lib/i18n/server";

export async function generateMetadata(): Promise<Metadata> {
  const t = (await pageDictionary()).myReviews;

  return {
    title: t.title,
    robots: { index: false },
  };
}

export default async function MyReviewsPage({ searchParams }: PageProps<"/[lang]/me">) {
  const t = await pageDictionary();

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-3xl leading-tight font-bold">{t.myReviews.title}</h1>
      <Suspense>
        <SentNotice searchParams={searchParams} />
      </Suspense>
      <Suspense fallback={<p className="text-muted-foreground">{t.loading.reviews}</p>}>
        <MyReviews />
      </Suspense>
      <Suspense>
        <MyRequests />
      </Suspense>
    </div>
  );
}

// Формы отзыва, нового обзорщика и привязки профиля приводят сюда и говорят, что отправили: форма отзыва — с ?sent=1
// (и новый, и изменённый отзыв уходят на модерацию), заявки — с ?request=.
async function SentNotice({ searchParams }: Pick<PageProps<"/[lang]/me">, "searchParams">) {
  const { sent, request } = await searchParams;
  const { notices } = (await pageDictionary()).myReviews;
  const notice = sent ? notices.review : typeof request === "string" && Object.hasOwn(notices, request) ? notices[request] : undefined;
  if (!notice) return null;

  return (
    <Alert>
      <AlertDescription>{notice}</AlertDescription>
    </Alert>
  );
}

async function MyReviews() {
  const api = await userApi();
  const { data, response } = await api.GET("/api/reviews/my");
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены.
  if (response.status === 401) redirect("/login?returnTo=/me");
  const reviews = data ?? failed(response);
  const locale = await pageLocale();
  const t = (await pageDictionary()).myReviews;

  if (reviews.length === 0)
    return (
      <p className="text-muted-foreground">
        {t.emptyBefore}<Link href="/" className="text-primary underline underline-offset-4">{t.emptyLink}</Link>.
      </p>
    );

  // Голоса и комментарии есть только у опубликованных отзывов: остальных в ответе нет.
  const published = reviews.filter((review) => review.status === "Published").map((review) => review.id);
  const reactions = new Map((await getReactions(published)).map((r) => [r.reviewId, r]));

  return (
    <div className="flex flex-col gap-4">
      {reviews.map((review) => {
        const found = review.id === null ? undefined : reactions.get(review.id);

        return (
          <ReviewCard key={review.id} review={review} showReviewer own locale={locale}>
            {found && <ReviewDiscussion reactions={found} authorId={review.userId} viewerId={review.userId} />}
          </ReviewCard>
        );
      })}
    </div>
  );
}

// Заявки на новых обзорщиков и материалы, запросы на привязку профиля — с решением модератора. Раздела нет, пока заявок нет.
async function MyRequests() {
  const api = await userApi();
  const [suggestions, claims, materials] = await Promise.all([
    api.GET("/api/suggestions/my"),
    api.GET("/api/claims/my"),
    api.GET("/api/materialsuggestions/my"),
  ]);
  // Просроченный токен уже обработал MyReviews.
  if (suggestions.response.status === 401) return null;
  const locale = await pageLocale();
  const t = (await pageDictionary()).myReviews;
  const items = [
    ...(suggestions.data ?? failed(suggestions.response)).map((s) => ({
      id: s.id,
      createdAt: s.createdAt,
      status: s.status,
      title: t.newReviewer(s.fullName, s.isSelf),
      link: s.status === "Approved" && s.reviewerId ? `/reviewers/${s.reviewerId}` : null,
    })),
    ...(claims.data ?? failed(claims.response)).map((c) => ({
      id: c.id,
      createdAt: c.createdAt,
      status: c.status,
      title: t.claim(c.reviewerName ?? ""),
      link: `/reviewers/${c.reviewerId}`,
    })),
    ...(materials.data ?? failed(materials.response)).map((m) => ({
      id: m.id,
      createdAt: m.createdAt,
      status: m.status,
      title: t.material(m.title, m.reviewerName ?? ""),
      link: `/reviewers/${m.reviewerId}`,
    })),
  ].sort((a, b) => b.createdAt.localeCompare(a.createdAt));

  if (items.length === 0) return null;

  return (
    <section className="flex flex-col gap-3 pt-4">
      <h2 className="font-display text-xl font-bold">{t.requests}</h2>
      <ul className="flex flex-col gap-2">
        {items.map((item) => (
          <li key={item.id} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 rounded-2xl border bg-card px-5 py-4">
            <span className="flex flex-col">
              <span className="font-semibold">{item.title}</span>
              <span className="text-sm text-muted-foreground">{formatDate(item.createdAt, locale)} · {requestStatusLabel(item.status, locale)}</span>
            </span>
            {item.link && (
              <Link href={item.link} className="text-sm font-semibold text-primary underline-offset-4 hover:underline">
                {t.openProfile}
              </Link>
            )}
          </li>
        ))}
      </ul>
    </section>
  );
}
