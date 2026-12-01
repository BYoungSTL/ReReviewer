import type { Metadata } from "next";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { ReviewForm } from "@/components/review-form";
import { failed, userApi } from "@/lib/api/client";
import { getCriteria, getGameOptions, getReviewer, getReviewerMaterials } from "@/lib/api/public";
import type { ReviewViewModel } from "@/lib/api/schema";
import { pageDictionary } from "@/lib/i18n/server";
import { updateReview, type ReviewFormValues } from "@/lib/reviews/actions";

export async function generateMetadata(): Promise<Metadata> {
  const t = await pageDictionary();

  return {
    title: t.editReview.metaTitle,
    robots: { index: false },
  };
}

export default async function EditReviewPage({ params }: PageProps<"/[lang]/reviews/[id]/edit">) {
  const t = await pageDictionary();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{t.loading.review}</p>}>
      <EditReview params={params} />
    </Suspense>
  );
}

async function EditReview({ params }: Pick<PageProps<"/[lang]/reviews/[id]/edit">, "params">) {
  const { id } = await params;

  const api = await userApi();
  const { data: myReviews, response } = await api.GET("/api/reviews/my");
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены.
  if (response.status === 401) redirect(`/login?returnTo=${encodeURIComponent(`/reviews/${id}/edit`)}`);
  // Отзыв ищется среди своих: GET /api/reviews/{id} отдал бы и чужой опубликованный.
  const review = (myReviews ?? failed(response)).find((review) => review.id === id);
  if (!review) notFound();

  const t = await pageDictionary();
  const [reviewer, materials, games, criteria] = await Promise.all([
    getReviewer(review.reviewerId),
    getReviewerMaterials(review.reviewerId),
    getGameOptions(),
    getCriteria(),
  ]);
  if (!reviewer) notFound();

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-3xl font-semibold tracking-tight">{t.editReview.heading}</h1>
        <p className="text-muted-foreground">
          <Link href={`/reviewers/${review.reviewerId}`} className="underline underline-offset-4">{reviewer.fullName}</Link>
        </p>
      </div>

      {/* Next.js хранит покинутую страницу скрытой вместе с полями формы (Activity). Черновик при этом сохраняется,
          но когда изменился сам отзыв, форму нужно создать заново: иначе после сохранения в ней останутся
          старые значения, и следующее сохранение затрёт правку. */}
      <ReviewForm
        key={review.updatedAt ?? review.createdAt}
        action={updateReview.bind(null, id)}
        materials={materials}
        games={games}
        criteria={criteria}
        initialValues={formValues(review)}
        submitLabel={t.editReview.submit}
        pendingLabel={t.common.saving}
        hint={review.status === "Published" ? t.editReview.hintPublished : t.editReview.hintOther}
      />
    </div>
  );
}

const formValues = (review: ReviewViewModel): ReviewFormValues =>
  ({
    text: review.text,
    score: review.score,
    materialIds: review.materials.map((material) => material.id),
    criterionScores: Object.fromEntries(review.criterionScores.map((score) => [score.criterionId, String(score.score)])),
    // Ждущие проверки или отклонённые вместе с отзывом: при сохранении они отправятся снова.
    newMaterials: review.newMaterials.map((material) => ({
      title: material.title,
      url: material.url,
      gameId: material.gameId,
      format: material.format,
      publishedAt: material.publishedAt ?? "",
    })),
  });
