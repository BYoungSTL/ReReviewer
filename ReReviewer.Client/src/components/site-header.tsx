import { Settings } from "lucide-react";
import Link from "next/link";
import { Suspense } from "react";
import { Avatar } from "@/components/avatar";
import { LanguageSwitch } from "@/components/language-switch";
import { LogoutButton } from "@/components/logout-button";
import { buttonVariants } from "@/components/ui/button";
import { isStaff } from "@/lib/auth/roles";
import { avatarUrl } from "@/lib/avatar";
import { getCurrentUser } from "@/lib/auth/session";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";

export function SiteHeader({ locale }: { locale: Locale }) {
  return (
    <header className="border-b">
      {/* flex-wrap: на телефоне меню с переключателем языка не помещается рядом с названием и переносится на вторую строку. */}
      <div className="mx-auto flex min-h-16 w-full max-w-6xl flex-wrap items-center justify-between gap-x-3 gap-y-1 px-4 py-2 sm:gap-x-4 sm:px-6">
        <div className="flex items-center gap-1 sm:gap-3">
          <Link href="/" className="flex items-center gap-2 pr-2 font-display text-base font-bold sm:gap-2.5 sm:text-lg">
            <span aria-hidden="true" className="flex size-7 items-center justify-center rounded-lg bg-primary text-sm text-primary-foreground sm:size-8">R</span>
            ReReviewer
          </Link>
          {/* Раздел для всех, поэтому ссылка — в статической оболочке, а не в меню вошедшего. */}
          <Link href="/news" className={buttonVariants({ variant: "ghost", size: "sm" })}>
            {getDictionary(locale).header.news}
          </Link>
        </div>
        {/* Меню читает cookie, поэтому приходит отдельно от статической оболочки страницы. Переключатель языка —
            в оболочке: язык известен при сборке. */}
        <div className="flex flex-wrap items-center gap-2 sm:gap-3">
          <Suspense fallback={<div className="h-7 w-40" />}>
            <UserMenu locale={locale} />
          </Suspense>
          <LanguageSwitch />
        </div>
      </div>
    </header>
  );
}

async function UserMenu({ locale }: { locale: Locale }) {
  const user = await getCurrentUser();
  const t = getDictionary(locale).header;

  if (!user)
    return (
      <nav className="flex items-center gap-1 sm:gap-2">
        <Link href="/login" className={buttonVariants({ variant: "ghost", size: "sm" })}>
          {t.signIn}
        </Link>
        <Link href="/register" className={buttonVariants({ size: "sm" })}>
          {t.register}
        </Link>
      </nav>
    );

  return (
    <nav className="flex items-center gap-2">
      {isStaff(user) && (
        <Link href="/admin/reviews" className={buttonVariants({ variant: "ghost", size: "sm" })}>
          {t.moderation}
        </Link>
      )}
      <Link href="/me" className={buttonVariants({ variant: "ghost", size: "sm" })}>
        {t.myReviews}
      </Link>
      {/* Имя и аватарка берутся из токена: после изменений в настройках он перевыпускается, и шапка обновляется.
          Аккаунт, привязанный к профилю обзорщика, и есть этот профиль: имя ведёт на него, настройки — отдельной кнопкой.
          Цвет инициалов — по Id профиля, как на странице обзорщика. */}
      <Link
        href={user.reviewerId ? `/reviewers/${user.reviewerId}` : "/settings"}
        aria-label={user.reviewerId ? t.yourProfile(user.name) : t.profileSettings(user.name)}
        className="flex min-h-9 items-center gap-2 rounded-full pr-1 text-sm text-muted-foreground hover:text-foreground"
      >
        <Avatar id={user.reviewerId ?? user.id} name={user.name} src={avatarUrl(user.id, user.avatar)} size="xs" />
        <span className="hidden sm:inline">{user.name}</span>
      </Link>
      {user.reviewerId && (
        <Link href="/settings" aria-label={t.settings} title={t.settings} className={buttonVariants({ variant: "ghost", size: "icon-sm" })}>
          <Settings aria-hidden="true" className="size-4" />
        </Link>
      )}
      <LogoutButton />
    </nav>
  );
}
