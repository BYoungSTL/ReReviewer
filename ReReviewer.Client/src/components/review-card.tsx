import Link from "next/link";
import type { ReactNode } from "react";
import { Avatar } from "@/components/avatar";
import { ScoreBadge } from "@/components/score-badge";
import { buttonVariants } from "@/components/ui/button";
import type { ReviewViewModel } from "@/lib/api/schema";
import { avatarUrl } from "@/lib/avatar";
import { formatDate, formatPercent, materialFormatLabel, reviewStatusLabel } from "@/lib/format";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { localTitle } from "@/lib/i18n/local-title";
import { SCORE_TEXT, scoreTone } from "@/lib/score";

// Отзыв пользователя об обзорщике. На странице обзорщика ссылка на него не нужна (showReviewer = false),
// в «Моих отзывах» — нужна. У своего отзыва (own) видны статус модерации и ссылка на правку.
// Автор с подтверждённым профилем обзорщика — это и есть его профиль: API отдаёт имя профиля, а имя ведёт на профиль.
// meta дописывается в строку с датой, children — под отзывом (например, кнопки модерации).
// Новые материалы из отзыва видны, пока отзыв не опубликован (автору и модератору): при одобрении отзыва они
// становятся материалами обзорщика и попадают в обычный список материалов отзыва.
// Карточку рисуют и серверные страницы, и клиентский список (ReviewsList), поэтому язык приходит пропсом.
export function ReviewCard({ review, showReviewer = false, own = false, locale, meta, children }: {
  review: ReviewViewModel;
  showReviewer?: boolean;
  own?: boolean;
  locale: Locale;
  meta?: ReactNode;
  children?: ReactNode;
}) {
  const t = getDictionary(locale).reviewCard;

  return (
    <article className="flex flex-col gap-3 rounded-2xl border bg-card p-5">
      <div className="flex items-start justify-between gap-3">
        <div className="flex min-w-0 items-center gap-3">
          {showReviewer
            ? <Avatar id={review.reviewerId} name={review.reviewerName ?? ""} size="sm" />
            : <Avatar id={review.userReviewerId ?? review.userId} name={review.userName ?? ""} src={avatarUrl(review.userId, review.userAvatarUpdatedAt)} size="sm" />}
          <div className="min-w-0">
            <div className="font-bold">
              {showReviewer ? (
                <Link href={`/reviewers/${review.reviewerId}`} className="hover:underline">
                  {review.reviewerName}
                </Link>
              ) : review.userReviewerId ? (
                <Link href={`/reviewers/${review.userReviewerId}`} className="hover:underline">
                  {review.userName}
                </Link>
              ) : review.userName}
            </div>
            <div className="text-sm text-muted-foreground">
              {formatDate(review.createdAt, locale)}
              {own && <> · {reviewStatusLabel(review.status, locale)}</>}
              {meta && <> · {meta}</>}
            </div>
          </div>
        </div>
        <ScoreBadge score={review.score} locale={locale} />
      </div>

      <p className="whitespace-pre-line text-foreground/90">{review.text}</p>

      {review.criterionScores.length > 0 && (
        <ul className="flex flex-wrap gap-2 text-sm">
          {review.criterionScores.map((score) => (
            <li key={score.criterionId} className="rounded-full bg-secondary px-2.5 py-0.5 text-secondary-foreground/80">
              {localTitle(score.criterionTitle, score.criterionTitleEn, locale)} <b className={SCORE_TEXT[scoreTone(score.score / 10)]}>{formatPercent(score.score, locale)}</b>
            </li>
          ))}
        </ul>
      )}

      {review.materials.length > 0 && (
        <p className="text-sm text-muted-foreground">
          {review.materials.length === 1 ? t.byMaterial : t.byMaterials}
          {review.materials.map((material, index) => (
            <span key={material.id}>
              {index > 0 && ", "}
              {material.url ? (
                <a href={material.url} target="_blank" rel="noopener noreferrer nofollow" className="text-primary underline-offset-4 hover:underline">
                  {material.title}
                </a>
              ) : material.title}
            </span>
          ))}
        </p>
      )}

      {review.status !== "Published" && review.newMaterials.length > 0 && (
        <div className="flex flex-col gap-1 text-sm">
          <p className="text-muted-foreground">
            {review.status === "Rejected" ? t.newRejected : t.newPending}
          </p>
          <ul className="flex flex-col gap-1">
            {review.newMaterials.map((material) => (
              <li key={material.url} className="flex flex-col">
                <a href={material.url} target="_blank" rel="noopener noreferrer nofollow" className="self-start break-all text-primary underline-offset-4 hover:underline">
                  {material.title}
                </a>
                <span className="text-muted-foreground">
                  {[
                    material.gameTitle,
                    materialFormatLabel(material.format, locale),
                    material.publishedAt && formatDate(material.publishedAt, locale),
                  ].filter(Boolean).join(" · ")}
                </span>
              </li>
            ))}
          </ul>
        </div>
      )}

      {own && (
        <Link href={`/reviews/${review.id}/edit`} className={`${buttonVariants({ variant: "outline", size: "sm" })} self-start`}>
          {t.edit}
        </Link>
      )}
      {children}
    </article>
  );
}
