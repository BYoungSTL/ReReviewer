import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { Avatar } from "@/components/avatar";
import { moderateReport } from "@/lib/admin/actions";
import { failed, userApi } from "@/lib/api/client";
import type { ReportedItemViewModel } from "@/lib/api/schema";
import { avatarUrl } from "@/lib/avatar";
import { formatDate } from "@/lib/format";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { pageDictionary, pageLocale } from "@/lib/i18n/server";
import { DecisionForm } from "../decision-form";
import { NoAccess } from "../no-access";
import { Pager, pageParam } from "../pager";

export async function generateMetadata(): Promise<Metadata> {
  return { title: (await pageDictionary()).admin.tabs.reports };
}

const PAGE_SIZE = 20;

export default async function ReportModerationPage({ searchParams }: PageProps<"/[lang]/admin/reports">) {
  const t = await pageDictionary();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{t.loading.reports}</p>}>
      <Queue searchParams={searchParams} />
    </Suspense>
  );
}

// Жалобы на отзывы, комментарии и аватарки: строка — то, на что пожаловались, вместе со всеми жалобами на это.
async function Queue({ searchParams }: Pick<PageProps<"/[lang]/admin/reports">, "searchParams">) {
  const page = pageParam((await searchParams).page);
  const locale = await pageLocale();
  const t = (await pageDictionary()).admin.reports;

  const api = await userApi();
  const { data, response } = await api.GET("/api/reports/moderation", { params: { query: { page, pageSize: PAGE_SIZE } } });
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены и заблокированные аккаунты.
  if (response.status === 401) redirect("/login?returnTo=/admin/reports");
  if (response.status === 403) return <NoAccess />;
  const queue = data ?? failed(response);

  if (queue.totalCount === 0)
    return <p className="text-muted-foreground">{t.empty}</p>;

  return (
    <div className="flex flex-col gap-4">
      <p className="text-muted-foreground">{t.intro(queue.totalCount)}</p>
      {queue.items.length === 0 && <p className="text-muted-foreground">{t.pageEmpty}</p>}
      {queue.items.map((item) => <Reported key={item.id} item={item} locale={locale} />)}
      <Pager basePath="/admin/reports" page={queue.page} totalPages={queue.totalPages} />
    </div>
  );
}

function Reported({ item, locale }: { item: ReportedItemViewModel; locale: Locale }) {
  const dictionary = getDictionary(locale);
  const t = dictionary.admin.reports;
  const reasons: Record<string, string> = dictionary.reports.reasons;
  const { kind, approve } = t.targets[item.target as keyof typeof t.targets];
  const isAvatar = item.target === "Avatar";
  const name = item.authorName ?? "";

  return (
    <article className="flex flex-col gap-4 rounded-2xl border bg-card p-5">
      <div className="flex items-start justify-between gap-3">
        <div className="flex min-w-0 items-center gap-4">
          {/* У жалобы на аватарку картинка — то, что решает модератор, поэтому она крупная. */}
          <Avatar
            id={item.authorReviewerId ?? item.authorId ?? item.id}
            name={name}
            src={item.authorId ? avatarUrl(item.authorId, item.authorAvatarUpdatedAt) : null}
            size={isAvatar ? "lg" : "sm"}
            className={isAvatar ? "size-28 sm:size-32" : undefined}
          />
          <div className="flex min-w-0 flex-col gap-0.5">
            <span className="text-sm font-semibold text-secondary-foreground/80">{kind}</span>
            <h2 className="text-lg leading-tight font-bold break-words">
              {/* Аккаунт, привязанный к профилю обзорщика, эта страница переадресует на профиль. */}
              {item.authorId ? <Link href={`/users/${item.authorId}`} className="hover:underline">{name}</Link> : name}
            </h2>
            {item.reviewerId && (
              <p className="text-sm text-muted-foreground">
                {t.about} <Link href={`/reviewers/${item.reviewerId}`} className="hover:text-foreground hover:underline">{item.reviewerName}</Link>
              </p>
            )}
          </div>
        </div>
        <span className="shrink-0 rounded-full bg-score-low/15 px-2.5 py-0.5 text-sm font-semibold text-score-low">{t.count(item.reports.length)}</span>
      </div>

      {item.text !== null && (
        <blockquote className="border-l-2 pl-4 break-words whitespace-pre-line text-foreground/90">{item.text}</blockquote>
      )}

      <ul className="flex flex-col gap-3 text-sm">
        {item.reports.map((report) => (
          <li key={report.id} className="flex flex-col gap-0.5">
            <span className="flex flex-wrap items-baseline gap-x-2">
              <b>{reasons[report.reason] ?? report.reason}</b>
              <span className="text-muted-foreground">{t.from(formatDate(report.createdAt, locale), report.reporterName)}</span>
            </span>
            {report.text && <p className="break-words whitespace-pre-line text-foreground/90">{report.text}</p>}
          </li>
        ))}
      </ul>

      <DecisionForm
        action={moderateReport.bind(null, item.id, {
          target: item.target,
          authorId: item.authorId,
          authorReviewerId: item.authorReviewerId,
          reviewerId: item.reviewerId,
        })}
        approveLabel={approve}
        rejectLabel={t.reject(item.reports.length)}
      />
    </article>
  );
}
