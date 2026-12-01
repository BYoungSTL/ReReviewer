import type { Metadata } from "next";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { ReviewCard } from "@/components/review-card";
import { ReviewForm } from "@/components/review-form";
import { buttonVariants } from "@/components/ui/button";
import { failed, userApi } from "@/lib/api/client";
import { getCriteria, getGameOptions, getReviewer, getReviewerMaterials, isGuid } from "@/lib/api/public";
import { getCurrentUser } from "@/lib/auth/session";
import { pageDictionary, pageLocale } from "@/lib/i18n/server";
import { createReview } from "@/lib/reviews/actions";

export async function generateMetadata(): Promise<Metadata> {
  const t = await pageDictionary();

  return {
    title: t.newReview.metaTitle,
    robots: { index: false },
  };
}

export default async function NewReviewPage({ params }: PageProps<"/[lang]/reviewers/[id]/review">) {
  const t = await pageDictionary();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{t.loading.form}</p>}>
      <NewReview params={params} />
    </Suspense>
  );
}

async function NewReview({ params }: Pick<PageProps<"/[lang]/reviewers/[id]/review">, "params">) {
  const { id } = await params;
  if (!isGuid(id)) notFound();

  const locale = await pageLocale();
  const t = await pageDictionary();
  const [reviewer, materials, games, criteria] = await Promise.all([
    getReviewer(id),
    getReviewerMaterials(id),
    getGameOptions(),
    getCriteria(),
  ]);
  if (!reviewer) notFound();

  const api = await userApi();
  const { data: myReviews, response } = await api.GET("/api/reviews/my");
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены.
  if (response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(`/reviewers/${id}/review`)}`);
  const existing = (myReviews ?? failed(response)).find((review) => review.reviewerId === id);
  const user = await getCurrentUser();
  const isOwner = user !== null && reviewer.userId === user.id;

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-3xl font-semibold tracking-tight">{t.newReview.heading}</h1>
        <p className="text-muted-foreground">
          <Link href={`/reviewers/${id}`} className="underline underline-offset-4">{reviewer.fullName}</Link>
        </p>
      </div>

      {isOwner ? (
        // Владелец профиля не видит кнопку «Написать отзыв» (reviewers/[id]/page.tsx), но может открыть адрес сам.
        // Оценить себя не даст и API.
        <>
          <p>{t.newReview.owner}</p>
          <Link href={`/reviewers/${id}/edit`} className={`${buttonVariants({ variant: "outline" })} self-start`}>
            {t.newReview.editProfile}
          </Link>
        </>
      ) : existing ? (
        <>
          <p>{t.newReview.already}</p>
          <ReviewCard review={existing} own locale={locale} />
          <Link href="/me" className={`${buttonVariants({ variant: "outline" })} self-start`}>
            {t.newReview.allMyReviews}
          </Link>
        </>
      ) : (
        // Next.js хранит покинутую страницу скрытой вместе с полями формы (Activity), в том числе после выхода.
        // Без key черновик одного пользователя увидел бы и мог отправить следующий, вошедший в этом же браузере.
        <ReviewForm
          key={user?.id}
          action={createReview.bind(null, id)}
          materials={materials}
          games={games}
          criteria={criteria}
          submitLabel={t.newReview.submit}
          pendingLabel={t.common.sending}
          hint={t.newReview.hint}
        />
      )}
    </div>
  );
}
