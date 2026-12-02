import { cn } from "cn";
import { Award, BadgeCheck, ChevronLeft, ExternalLink, FileText, Mic, Pencil, PenLine, Radio, Video, type LucideIcon } from "lucide-react";
import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { Avatar } from "@/components/avatar";
import { ReportButton } from "@/components/report-button";
import { ReviewsList } from "@/components/reviews-list";
import { SortLinks } from "@/components/sort-menu";
import { buttonVariants } from "@/components/ui/button";
import { userApi } from "@/lib/api/client";
import { getBadges, getReviewer, getReviewerMaterials, getReviewerRating, getReviewerReviews, getUserReviews, isGuid } from "@/lib/api/public";
import type { MaterialViewModel, PagedViewModelOfReviewViewModel, ReviewerRatingViewModel, ReviewerViewModel, ReviewReactionsViewModel } from "@/lib/api/schema";
import { getCurrentUser } from "@/lib/auth/session";
import { avatarUrl } from "@/lib/avatar";
import { getReactions } from "@/lib/discussion/server";
import { formatDate, formatPercent, formatScore, materialFormatLabel } from "@/lib/format";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { localTitle } from "@/lib/i18n/local-title";
import { pageLocale } from "@/lib/i18n/server";
import { currentOutlets, linkLabel, outletPeriod, pastOutlets } from "@/lib/reviewers";
import { SCORE_BG, SCORE_TEXT, scoreTone } from "@/lib/score";
import { parseSort, sortHrefs, type Sort } from "@/lib/sort";
import { BadgeNominations } from "./badge-nominations";

const FORMAT_ICONS: Record<string, LucideIcon> = {
  Video,
  Article: FileText,
  Stream: Radio,
  Podcast: Mic,
};

// Главная страница для поиска: «отзывы о <обзорщик>». Заголовок и описание — в метатегах и Open Graph,
// чтобы ссылка в Telegram или Discord разворачивалась в карточку. Данные кэшируются (lib/api/public.ts),
// поэтому generateMetadata и страница не запрашивают API дважды.
export async function generateMetadata({ params }: PageProps<"/[lang]/reviewers/[id]">): Promise<Metadata> {
  const { id } = await params;
  const locale = await pageLocale();
  const t = getDictionary(locale).reviewer;
  const reviewer = isGuid(id) ? await getReviewer(id) : null;
  if (!reviewer) return { title: t.notFound };

  const rating = await getReviewerRating(id);
  const description = rating?.reviewCount && rating.averageScore !== null
    ? t.metaDescription(reviewer.fullName, formatScore(rating.averageScore, locale), rating.reviewCount)
    : t.metaDescriptionEmpty(reviewer.fullName);

  return {
    title: reviewer.fullName,
    description,
    openGraph: { title: reviewer.fullName, description, type: "profile" },
  };
}

// Вкладка «От обзорщика» в адресе: ею можно поделиться, и на неё ведёт страница привязанного аккаунта (/users/[id]).
const WRITTEN_TAB = "written";

// Знаки, на которые текущий пользователь номинировал обзорщика. Без кэша: это данные вошедшего.
// Просроченный токен — как будто номинаций нет; при нажатии на знак Server Action уведёт на вход.
async function myNominations(reviewerId: string) {
  const api = await userApi();
  const { data } = await api.GET("/api/nominations/my", { params: { query: { reviewerId } } });

  return data ?? [];
}

export default async function ReviewerPage({ params, searchParams }: PageProps<"/[lang]/reviewers/[id]">) {
  const locale = await pageLocale();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{getDictionary(locale).loading.profile}</p>}>
      <ReviewerProfile locale={locale} params={params} searchParams={searchParams} />
    </Suspense>
  );
}

async function ReviewerProfile({ locale, params, searchParams }: { locale: Locale } & Pick<PageProps<"/[lang]/reviewers/[id]">, "params" | "searchParams">) {
  const t = getDictionary(locale).reviewer;
  const [{ id }, { tab, sort: sortParam }] = await Promise.all([params, searchParams]);
  if (!isGuid(id)) notFound();
  // Порядок отзывов — в адресе (?sort=), см. SortLinks. Он общий для обеих вкладок.
  const sort = parseSort(sortParam);

  const [reviewer, rating, reviews, materials, user] = await Promise.all([
    getReviewer(id),
    getReviewerRating(id),
    getReviewerReviews(id, sort),
    getReviewerMaterials(id),
    getCurrentUser(),
  ]);
  if (!reviewer) notFound();
  // Владелец подтверждённого профиля видит «Редактировать профиль» вместо «Написать отзыв». Это только интерфейс:
  // какой профиль менять, API определяет по токену.
  const isOwner = user !== null && reviewer.userId === user.id;
  // Профиль, подтверждённый модератором, и аккаунт обзорщика — один профиль: здесь же отзывы, которые он сам
  // написал о других обзорщиках. Первые страницы обеих вкладок загружаются сразу, чтобы показать их счётчики.
  const written = reviewer.userId ? await getUserReviews(reviewer.userId, sort) : null;
  // Номинировать можно на знаки, которых у обзорщика ещё нет. Свои номинации — только вошедшему и не владельцу:
  // свой профиль номинировать нельзя, и для владельца блока нет.
  const awardedIds = reviewer.badges.map((badge) => badge.badgeId);
  const [catalog, nominatedIds, reactions] = await Promise.all([
    getBadges(),
    user && !isOwner ? myNominations(id) : Promise.resolve([]),
    getReactions([...reviews.items, ...(written?.items ?? [])].map((review) => review.id)),
  ]);
  const nominatable = catalog
    .flatMap((badge) => (badge.id === null || awardedIds.includes(badge.id) ? [] : [{ id: badge.id, title: localTitle(badge.title, badge.titleEn, locale) }]));

  return (
    <div className="flex flex-col gap-7">
      <Link href="/" className="inline-flex min-h-11 items-center gap-1.5 self-start font-semibold text-muted-foreground hover:text-foreground">
        <ChevronLeft aria-hidden="true" className="size-4" />
        {t.allReviewers}
      </Link>

      <ProfileHeader id={id} reviewer={reviewer} isOwner={isOwner} viewerId={user?.id ?? null} locale={locale} />

      <div className="flex flex-wrap items-start gap-6">
        <RatingPanel rating={rating} locale={locale} />

        <div className="flex min-w-0 flex-[999_1_560px] flex-col gap-8">
          <Materials reviewerId={id} materials={materials} locale={locale} />

          {!isOwner && nominatable.length > 0 && (
            <section className="flex flex-col gap-3">
              <div className="flex flex-col gap-1">
                <h2 className="font-display text-xl font-bold">{t.nominateTitle}</h2>
                <p className="text-sm text-muted-foreground">{t.nominateText}</p>
              </div>
              {user ? (
                <BadgeNominations reviewerId={id} badges={nominatable} nominatedIds={nominatedIds} />
              ) : (
                <p className="text-sm">
                  <Link href={`/login?returnTo=${encodeURIComponent(`/reviewers/${id}`)}`} className="font-semibold text-primary underline-offset-4 hover:underline">
                    {t.signIn}
                  </Link>
                  {t.signInToNominate}
                </p>
              )}
            </section>
          )}

          <section className="flex flex-col gap-3">
            {written && reviewer.userId ? (
              <ReviewTabs
                id={id}
                about={reviews}
                written={written}
                writtenBy={reviewer.userId}
                showWritten={tab === WRITTEN_TAB}
                sort={sort}
                reactions={reactions}
                viewerId={user?.id ?? null}
                locale={locale}
              />
            ) : (
              <>
                <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
                  <h2 className="font-display text-xl font-bold">
                    {t.reviews} <span className="font-medium text-muted-foreground">{reviews.totalCount}</span>
                  </h2>
                  <SortLinks value={sort} hrefs={sortHrefs(`/reviewers/${id}`)} className="-mr-2.5" />
                </div>
                <ReviewsList source={{ kind: "reviewer", id }} firstPage={reviews} firstReactions={reactions} sort={sort} viewerId={user?.id ?? null} />
              </>
            )}
          </section>
        </div>
      </div>
    </div>
  );
}

// Две вкладки подтверждённого профиля: отзывы читателей об этом обзорщике и отзывы, которые он сам оставил
// о других обзорщиках со своего аккаунта. Вкладки — ссылки: вкладка «От обзорщика» открывается по ?tab=written.
// Выбранный порядок при переходе на другую вкладку сохраняется.
function ReviewTabs({ id, about, written, writtenBy, showWritten, sort, reactions, viewerId, locale }: {
  id: string;
  about: PagedViewModelOfReviewViewModel;
  written: PagedViewModelOfReviewViewModel;
  writtenBy: string;
  showWritten: boolean;
  sort: Sort;
  reactions: ReviewReactionsViewModel[];
  viewerId: string | null;
  locale: Locale;
}) {
  const t = getDictionary(locale).reviewer;
  const aboutHrefs = sortHrefs(`/reviewers/${id}`);
  const writtenHrefs = sortHrefs(`/reviewers/${id}`, { tab: WRITTEN_TAB });
  const tabs = [
    { label: t.tabAbout, count: about.totalCount, href: aboutHrefs[sort], active: !showWritten },
    { label: t.tabWritten, count: written.totalCount, href: writtenHrefs[sort], active: showWritten },
  ];
  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
        <h2 className="font-display text-xl font-bold">{t.reviews}</h2>
        <SortLinks value={sort} hrefs={showWritten ? writtenHrefs : aboutHrefs} className="-mr-2.5" />
      </div>
      <nav aria-label={t.reviews} className="flex flex-wrap gap-1 border-b pb-2">
        {tabs.map((tab) => (
          <Link
            key={tab.href}
            href={tab.href}
            scroll={false}
            replace
            aria-current={tab.active ? "page" : undefined}
            className={cn(buttonVariants({ variant: tab.active ? "secondary" : "ghost", size: "sm" }), "gap-1.5")}
          >
            {tab.label}
            <span className="font-medium text-muted-foreground tabular-nums">{tab.count}</span>
          </Link>
        ))}
      </nav>
      {/* key — чтобы при смене вкладки список начинался заново, а не с подгруженных страниц другой вкладки. */}
      {showWritten
        ? <ReviewsList key="written" source={{ kind: "user", id: writtenBy }} firstPage={written} firstReactions={reactions} sort={sort} viewerId={viewerId} />
        : <ReviewsList key="about" source={{ kind: "reviewer", id }} firstPage={about} firstReactions={reactions} sort={sort} viewerId={viewerId} />}
    </>
  );
}

function ProfileHeader({ id, reviewer, isOwner, viewerId, locale }: {
  id: string;
  reviewer: ReviewerViewModel;
  isOwner: boolean;
  viewerId: string | null;
  locale: Locale;
}) {
  const t = getDictionary(locale);
  const current = currentOutlets(reviewer);
  const past = pastOutlets(reviewer);

  return (
    <section className="flex flex-col gap-6 rounded-3xl border bg-card p-6 sm:p-7">
      <div className="flex flex-wrap items-end justify-between gap-6">
        <div className="flex min-w-0 flex-wrap items-center gap-5">
          {/* Аватарка привязанного аккаунта — она же аватарка профиля. */}
          <Avatar id={id} name={reviewer.fullName} src={reviewer.userId ? avatarUrl(reviewer.userId, reviewer.avatarUpdatedAt) : null} size="lg" />
          <div className="flex min-w-0 flex-col gap-2">
            <h1 className="text-3xl leading-tight font-bold sm:text-4xl">{reviewer.fullName}</h1>
            <p className="text-secondary-foreground/85">
              {current.length > 0
                ? current.map((outlet) => outlet.startedAt
                  ? `${outlet.outletName} · ${t.reviewer.since(outlet.startedAt.slice(0, 4))}`
                  : outlet.outletName).join(", ")
                : t.common.independent}
            </p>
            {past.length > 0 && (
              <p className="text-sm text-muted-foreground">
                {t.reviewer.formerly} {past.map((outlet) => `${outlet.outletName}, ${outletPeriod(outlet)}`).join("; ")}
              </p>
            )}
            {(reviewer.genres.length > 0 || reviewer.badges.length > 0) && (
              <ul className="flex flex-wrap gap-1.5 pt-1">
                {reviewer.genres.map((genre) => (
                  <li key={genre.id} className="rounded-full bg-secondary px-2.5 py-0.5 text-sm text-secondary-foreground/80">{genre.title}</li>
                ))}
                {reviewer.badges.map((badge) => (
                  <li key={badge.badgeId} className="inline-flex items-center gap-1.5 rounded-full bg-score-mid/15 px-2.5 py-0.5 text-sm text-score-mid">
                    <Award aria-hidden="true" className="size-3.5" />
                    {localTitle(badge.badgeTitle, badge.badgeTitleEn, locale)}
                  </li>
                ))}
              </ul>
            )}
            {/* Привязанный профиль подтверждён модератором (запрос «это я»), к остальным можно отправить такой запрос. */}
            {reviewer.userId ? (
              <p className="inline-flex items-center gap-1.5 text-sm font-semibold text-primary">
                <BadgeCheck aria-hidden="true" className="size-4" />
                {t.reviewer.verified}
              </p>
            ) : (
              <Link href={`/reviewers/${id}/claim`} className="self-start text-sm text-muted-foreground underline-offset-4 hover:text-foreground hover:underline">
                {t.reviewer.claim}
              </Link>
            )}
            {reviewer.userId && reviewer.avatarUpdatedAt && !isOwner && (
              <ReportButton
                key={viewerId}
                subjects={[{ target: "Avatar", id: reviewer.userId }]}
                viewerId={viewerId}
                label={t.reports.reportAvatar}
                className="-ml-2.5 self-start"
              />
            )}
          </div>
        </div>
        {isOwner ? (
          <Link href={`/reviewers/${id}/edit`} className={cn(buttonVariants({ size: "lg", variant: "outline" }), "h-12 gap-2 px-5 text-base font-bold")}>
            <Pencil aria-hidden="true" className="size-4" />
            {t.reviewer.editProfile}
          </Link>
        ) : (
          // Для гостей ссылка ведёт на вход, а после него — обратно к форме (см. proxy.ts).
          <Link href={`/reviewers/${id}/review`} className={cn(buttonVariants({ size: "lg" }), "h-12 gap-2 px-5 text-base font-bold")}>
            <PenLine aria-hidden="true" className="size-4" />
            {t.reviewer.writeReview}
          </Link>
        )}
      </div>
      {(reviewer.about || reviewer.links.length > 0) && <About about={reviewer.about} links={reviewer.links} locale={locale} />}
    </section>
  );
}

// «О себе» и ссылки пишет сам обзорщик. API пропускает только адреса http и https; nofollow и ugc — для поисковиков.
function About({ about, links, locale }: { about: string | null; links: string[]; locale: Locale }) {
  return (
    <div className="flex flex-col gap-3 border-t pt-5">
      {about && <p className="max-w-3xl break-words whitespace-pre-line text-foreground/90">{about}</p>}
      {links.length > 0 && (
        <ul className="flex flex-wrap gap-2">
          {links.map((link) => (
            <li key={link}>
              <a
                href={link}
                target="_blank"
                rel="noopener noreferrer nofollow ugc"
                className="inline-flex min-h-9 items-center gap-1.5 rounded-full border border-input px-3 text-sm font-semibold hover:border-primary/60"
              >
                {linkLabel(link, locale)}
                <ExternalLink aria-hidden="true" className="size-3.5 text-muted-foreground" />
              </a>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function RatingPanel({ rating, locale }: { rating: ReviewerRatingViewModel | null; locale: Locale }) {
  const t = getDictionary(locale).reviewer;
  const score = rating && rating.reviewCount > 0 ? rating.averageScore : null;

  return (
    <aside aria-label={t.rating} className="flex flex-[1_1_320px] flex-col gap-6 rounded-3xl border bg-card p-6">
      {rating === null || score === null ? (
        <div className="flex flex-col gap-2">
          <span className="font-display text-2xl font-bold">{t.noScoresYet}</span>
          <p className="text-muted-foreground">{t.ratingLater}</p>
        </div>
      ) : (
        <>
          <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
            <span className={cn("font-display text-6xl leading-none font-bold tabular-nums", SCORE_TEXT[scoreTone(score)])}>
              {formatScore(score, locale)}
            </span>
            <span className="text-muted-foreground">{t.outOf10(rating.reviewCount)}</span>
          </div>
          <Distribution scores={rating.scores} locale={locale} />
        </>
      )}
      {rating && <Criteria criteria={rating.criteria} locale={locale} />}
    </aside>
  );
}

function Distribution({ scores, locale }: { scores: ReviewerRatingViewModel["scores"]; locale: Locale }) {
  const t = getDictionary(locale).reviewer;
  const max = Math.max(1, ...scores.map((s) => s.count));
  const description = scores
    .filter((s) => s.count > 0)
    .map((s) => t.distributionItem(s.score, s.count))
    .join(", ");

  return (
    <div className="flex flex-col gap-2">
      <h2 className="text-sm font-bold tracking-wider text-secondary-foreground/80 uppercase">{t.distribution}</h2>
      <div role="img" aria-label={`${t.distribution}: ${description}`} className="grid grid-cols-10 grid-rows-[4.5rem] items-end gap-1.5">
        {scores.map((s) => (
          <div
            key={s.score}
            className={cn("rounded", s.count > 0 ? SCORE_BG[scoreTone(s.score)] : "bg-input")}
            style={{ height: s.count > 0 ? `${Math.max(15, (s.count / max) * 100)}%` : "4px" }}
          />
        ))}
      </div>
      <div aria-hidden="true" className="grid grid-cols-10 gap-1.5 text-center text-xs text-muted-foreground tabular-nums">
        {scores.map((s) => <span key={s.score}>{s.score}</span>)}
      </div>
    </div>
  );
}

// Критерии обязательны в каждом отзыве, поэтому API отдаёт их всегда, даже без отзывов.
// Средний процент по каждому критерию, от лучшего; критерии без оценок — в конце, с прочерком.
// Цвет — по той же шкале, что и оценки 1–10: 80 % и выше, от 60 до 80, ниже 60.
function Criteria({ criteria, locale }: { criteria: ReviewerRatingViewModel["criteria"]; locale: Locale }) {
  if (criteria.length === 0) return null;

  const t = getDictionary(locale).reviewer;
  const sorted = [...criteria].sort((a, b) => (b.averageScore ?? -1) - (a.averageScore ?? -1));

  return (
    <div className="flex flex-col gap-4">
      <h2 className="text-sm font-bold tracking-wider text-secondary-foreground/80 uppercase">{t.byCriteria}</h2>
      {sorted.map((criterion) => (
        <div key={criterion.criterionId} className="flex flex-col gap-1.5">
          <div className="flex justify-between gap-3">
            <span>{localTitle(criterion.title, criterion.titleEn, locale)}</span>
            {criterion.averageScore === null ? (
              <span className="shrink-0 text-sm text-muted-foreground">{t.noCriterionScores}</span>
            ) : (
              <span className="shrink-0 font-bold tabular-nums">
                {formatPercent(criterion.averageScore, locale)}{" "}
                <span className="text-sm font-medium text-muted-foreground">· {t.criterionScoreCount(criterion.scoreCount)}</span>
              </span>
            )}
          </div>
          <div className="h-2 rounded-full bg-border">
            {criterion.averageScore !== null && (
              <div
                className={cn("h-2 rounded-full", SCORE_BG[scoreTone(criterion.averageScore / 10)])}
                style={{ width: `${criterion.averageScore}%` }}
              />
            )}
          </div>
        </div>
      ))}
    </div>
  );
}

// Материалы добавляют модераторы, а предложить новый может любой вошедший: он появится здесь после проверки.
// Блок виден и без материалов — ради ссылки «Предложить материал». Гостя ссылка уведёт на вход (proxy.ts).
function Materials({ reviewerId, materials, locale }: { reviewerId: string; materials: MaterialViewModel[]; locale: Locale }) {
  const t = getDictionary(locale).reviewer;

  return (
    <section className="flex flex-col gap-3">
      <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
        <h2 className="font-display text-xl font-bold">
          {t.materials} <span className="font-medium text-muted-foreground">{materials.length}</span>
        </h2>
        <Link href={`/reviewers/${reviewerId}/materials/new`} className="text-sm font-semibold text-primary underline-offset-4 hover:underline">
          {t.suggestMaterial}
        </Link>
      </div>
      {materials.length === 0 && (
        <p className="text-muted-foreground">{t.noMaterials}</p>
      )}
      <ul className="flex flex-col gap-2">
        {materials.map((material) => {
          const Icon = FORMAT_ICONS[material.format] ?? FileText;

          return (
            <li key={material.id}>
              <a
                href={material.url}
                target="_blank"
                rel="noopener noreferrer nofollow"
                className="flex items-center gap-3.5 rounded-2xl border bg-card px-4 py-3.5 transition-colors hover:border-primary/60"
              >
                <span aria-hidden="true" className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-secondary text-secondary-foreground/80">
                  <Icon className="size-5" />
                </span>
                <span className="flex min-w-0 flex-col">
                  <span className="font-semibold break-words">{material.title}</span>
                  <span className="text-sm text-muted-foreground">
                    {[
                      materialFormatLabel(material.format, locale),
                      material.gameTitle,
                      material.outletName,
                      material.publishedAt && formatDate(material.publishedAt, locale),
                    ].filter(Boolean).join(" · ")}
                  </span>
                </span>
              </a>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
