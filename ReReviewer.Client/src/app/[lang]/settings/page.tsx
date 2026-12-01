import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense, type ReactNode } from "react";
import { buttonVariants } from "@/components/ui/button";
import { failed, userApi } from "@/lib/api/client";
import { getReviewers } from "@/lib/api/public";
import { avatarUrl } from "@/lib/avatar";
import type { Dictionary } from "@/lib/i18n/dictionaries";
import { pageDictionary } from "@/lib/i18n/server";
import { AvatarSettings } from "./avatar-settings";
import { ClaimSelectForm } from "./claim-select-form";
import { PasswordForm } from "./password-form";
import { ProfileForm } from "./profile-form";

export async function generateMetadata(): Promise<Metadata> {
  const t = await pageDictionary();

  return {
    title: t.settings.title,
    robots: { index: false },
  };
}

export default async function SettingsPage() {
  const t = await pageDictionary();

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
      <h1 className="text-3xl leading-tight font-bold">{t.settings.title}</h1>
      <Suspense fallback={<p className="text-muted-foreground">{t.loading.profile}</p>}>
        <Settings t={t} />
      </Suspense>
    </div>
  );
}

async function Settings({ t }: { t: Dictionary }) {
  const api = await userApi();
  const [me, claims, suggestions, reviewers] = await Promise.all([
    api.GET("/api/auth/me"),
    api.GET("/api/claims/my"),
    api.GET("/api/suggestions/my"),
    getReviewers(),
  ]);
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены.
  if (me.response.status === 401) redirect("/login?returnTo=/settings");
  const user = me.data ?? failed(me.response);
  const userId = user.id ?? "";
  const src = avatarUrl(userId, user.avatarUpdatedAt);

  return (
    <>
      <Section title={t.settings.avatar}>
        <AvatarSettings key={src ?? "none"} id={user.reviewerId ?? userId} name={user.reviewerName ?? user.name} src={src} />
      </Section>
      <Section title={t.settings.profile}>
        <ProfileForm
          name={user.name}
          email={user.email}
          reviewer={user.reviewerId ? { id: user.reviewerId, name: user.reviewerName ?? user.name } : null}
        />
      </Section>
      <Section title={t.settings.password}>
        <PasswordForm />
      </Section>
      <Section title={t.settings.reviewerProfile} description={t.settings.reviewerProfileHint}>
        <ReviewerLink
          t={t.settings}
          userReviewerId={user.reviewerId}
          reviewers={reviewers}
          pendingClaim={(claims.data ?? failed(claims.response)).find((claim) => claim.status === "Pending")}
          pendingSelf={(suggestions.data ?? failed(suggestions.response)).find((s) => s.isSelf && s.status === "Pending")}
        />
      </Section>
    </>
  );
}

// Привязать можно только свободный профиль и только если у аккаунта ещё нет привязки или заявки на неё.
function ReviewerLink({ t, userReviewerId, reviewers, pendingClaim, pendingSelf }: {
  t: Dictionary["settings"];
  userReviewerId: string | null;
  reviewers: Awaited<ReturnType<typeof getReviewers>>;
  pendingClaim?: { reviewerId: string; reviewerName: string | null };
  pendingSelf?: { fullName: string };
}) {
  const link = (id: string | null, name: ReactNode) =>
    <Link href={`/reviewers/${id}`} className="text-primary underline-offset-4 hover:underline">{name}</Link>;

  if (userReviewerId) {
    const linked = reviewers.find((reviewer) => reviewer.id === userReviewerId);

    return (
      <div className="flex flex-col gap-4">
        <p>{t.linkedBefore}{link(userReviewerId, linked?.fullName ?? t.linkedFallback)}.</p>
        <Link href={`/reviewers/${userReviewerId}/edit`} className={`${buttonVariants({ variant: "outline" })} self-start`}>
          {t.editReviewerProfile}
        </Link>
      </div>
    );
  }
  if (pendingClaim)
    return <p>{t.claimPendingBefore}{link(pendingClaim.reviewerId, pendingClaim.reviewerName)}{t.claimPendingAfter}</p>;
  if (pendingSelf)
    return <p>{t.selfPending(pendingSelf.fullName)}</p>;

  const free = reviewers
    .filter((reviewer) => reviewer.userId === null && reviewer.id !== null)
    .map((reviewer) => ({ id: reviewer.id!, name: reviewer.fullName }))
    .sort((a, b) => a.name.localeCompare(b.name, "ru"));

  return (
    <div className="flex flex-col gap-4">
      {free.length > 0 && <ClaimSelectForm reviewers={free} />}
      <p className="text-sm text-muted-foreground">
        {t.notOnSite}{" "}
        <Link href="/reviewers/new?self=1" className="text-primary underline-offset-4 hover:underline">{t.suggestSelf}</Link>.
      </p>
    </div>
  );
}

function Section({ title, description, children }: { title: string; description?: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-4 rounded-3xl border bg-card p-6">
      <div className="flex flex-col gap-1">
        <h2 className="font-display text-xl font-bold">{title}</h2>
        {description && <p className="text-sm text-muted-foreground">{description}</p>}
      </div>
      {children}
    </section>
  );
}
