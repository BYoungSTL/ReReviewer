import type { Metadata } from "next";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { Avatar } from "@/components/avatar";
import { ReportButton } from "@/components/report-button";
import { ReviewsList } from "@/components/reviews-list";
import { getPublicUser, getUserReviews, isGuid } from "@/lib/api/public";
import { getCurrentUser } from "@/lib/auth/session";
import { avatarUrl } from "@/lib/avatar";
import { getReactions } from "@/lib/discussion/server";
import { formatDate } from "@/lib/format";
import { getDictionary } from "@/lib/i18n/dictionaries";
import type { Locale } from "@/lib/i18n/config";
import { pageLocale } from "@/lib/i18n/server";

// Публичная страница пользователя: имя, аватарка и опубликованные отзывы. Почты и ролей API здесь не отдаёт.
// Аккаунт, привязанный модератором к профилю обзорщика, отдельной страницы не имеет: его профиль — страница
// обзорщика, а свои отзывы там на вкладке «От обзорщика». Туда эта страница и переадресует.
// В поиск страница не попадает: искать стоит обзорщиков, а не участников сайта.
export async function generateMetadata({ params }: PageProps<"/[lang]/users/[id]">): Promise<Metadata> {
  const { id } = await params;
  const t = getDictionary(await pageLocale()).userPage;
  const user = isGuid(id) ? await getPublicUser(id) : null;

  return {
    title: user?.name ?? t.notFound,
    robots: { index: false },
  };
}

export default async function UserPage({ params }: PageProps<"/[lang]/users/[id]">) {
  const locale = await pageLocale();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{getDictionary(locale).loading.profile}</p>}>
      <UserProfile locale={locale} params={params} />
    </Suspense>
  );
}

async function UserProfile({ locale, params }: { locale: Locale } & Pick<PageProps<"/[lang]/users/[id]">, "params">) {
  const { reports, userPage: t } = getDictionary(locale);
  const { id } = await params;
  if (!isGuid(id)) notFound();

  const [user, reviews] = await Promise.all([getPublicUser(id), getUserReviews(id)]);
  if (!user) notFound();
  if (user.reviewerId) redirect(`/reviewers/${user.reviewerId}?tab=written`);
  const [viewer, reactions] = await Promise.all([getCurrentUser(), getReactions(reviews.items.map((review) => review.id))]);

  return (
    <div className="flex flex-col gap-7">
      <section className="flex flex-wrap items-center gap-5 rounded-3xl border bg-card p-6 sm:p-7">
        <Avatar id={user.id} name={user.name} src={avatarUrl(user.id, user.avatarUpdatedAt)} size="lg" />
        <div className="flex min-w-0 flex-col gap-2">
          <h1 className="text-3xl leading-tight font-bold break-words sm:text-4xl">{user.name}</h1>
          <p className="text-secondary-foreground/85">{t.since(formatDate(user.createdAt, locale))}</p>
          {user.avatarUpdatedAt && viewer?.id !== user.id && (
            <ReportButton
              key={viewer?.id}
              subjects={[{ target: "Avatar", id: user.id }]}
              viewerId={viewer?.id ?? null}
              label={reports.reportAvatar}
              className="-ml-2.5 self-start"
            />
          )}
        </div>
      </section>

      <section className="flex flex-col gap-3">
        <h2 className="font-display text-xl font-bold">
          {t.reviews} <span className="font-medium text-muted-foreground">{reviews.totalCount}</span>
        </h2>
        <ReviewsList source={{ kind: "user", id }} firstPage={reviews} firstReactions={reactions} viewerId={viewer?.id ?? null} />
      </section>
    </div>
  );
}
