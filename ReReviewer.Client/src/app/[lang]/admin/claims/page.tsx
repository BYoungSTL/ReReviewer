import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { moderateClaim } from "@/lib/admin/actions";
import { failed, userApi } from "@/lib/api/client";
import { formatDate } from "@/lib/format";
import { pageDictionary, pageLocale } from "@/lib/i18n/server";
import { DecisionForm } from "../decision-form";
import { NoAccess } from "../no-access";
import { Pager, pageParam } from "../pager";

export async function generateMetadata(): Promise<Metadata> {
  return { title: (await pageDictionary()).admin.tabs.claims };
}

const PAGE_SIZE = 20;

export default async function ClaimModerationPage({ searchParams }: PageProps<"/[lang]/admin/claims">) {
  const t = await pageDictionary();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{t.loading.requests}</p>}>
      <Queue searchParams={searchParams} />
    </Suspense>
  );
}

// Запросы «это я», первым — тот, что ждёт дольше всех.
async function Queue({ searchParams }: Pick<PageProps<"/[lang]/admin/claims">, "searchParams">) {
  const page = pageParam((await searchParams).page);
  const locale = await pageLocale();
  const t = (await pageDictionary()).admin;

  const api = await userApi();
  const { data, response } = await api.GET("/api/claims/moderation", { params: { query: { page, pageSize: PAGE_SIZE } } });
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены и заблокированные аккаунты.
  if (response.status === 401) redirect("/login?returnTo=/admin/claims");
  if (response.status === 403) return <NoAccess />;
  const queue = data ?? failed(response);

  if (queue.totalCount === 0)
    return <p className="text-muted-foreground">{t.claims.empty}</p>;

  return (
    <div className="flex flex-col gap-4">
      <p className="text-muted-foreground">{t.claims.intro(queue.totalCount)}</p>
      {queue.items.length === 0 && <p className="text-muted-foreground">{t.claims.pageEmpty}</p>}
      {queue.items.map((claim) => (
        <article key={claim.id} className="flex flex-col gap-3 rounded-2xl border bg-card p-5">
          <div className="flex flex-col gap-1">
            <h2 className="text-lg font-bold">
              <Link href={`/reviewers/${claim.reviewerId}`} className="hover:underline">{claim.reviewerName}</Link>
            </h2>
            <p className="text-sm text-muted-foreground">
              {t.claims.from(formatDate(claim.createdAt, locale), claim.userName ?? "")}
            </p>
          </div>
          <div className="flex flex-col gap-1">
            <span className="text-sm font-semibold text-secondary-foreground/80">{t.claims.howToCheck}</span>
            <p className="break-words whitespace-pre-line text-foreground/90">{claim.note}</p>
          </div>
          <DecisionForm action={moderateClaim.bind(null, claim.id ?? "", claim.reviewerId, claim.userId)} />
        </article>
      ))}
      <Pager basePath="/admin/claims" page={queue.page} totalPages={queue.totalPages} />
    </div>
  );
}
