import type { Metadata } from "next";
import Form from "next/form";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { moderateUser } from "@/lib/admin/actions";
import { failed, userApi } from "@/lib/api/client";
import type { RoleViewModel, UserViewModel } from "@/lib/api/schema";
import { getCurrentUser } from "@/lib/auth/session";
import { formatDate, roleLabel } from "@/lib/format";
import { pageDictionary, pageLocale } from "@/lib/i18n/server";
import type { Locale } from "@/lib/i18n/config";
import { getDictionary } from "@/lib/i18n/dictionaries";
import { NoAccess } from "../no-access";
import { UserModeration } from "./user-moderation";

export async function generateMetadata(): Promise<Metadata> {
  return { title: (await pageDictionary()).admin.tabs.users };
}

export default async function UsersPage({ searchParams }: PageProps<"/[lang]/admin/users">) {
  const t = await pageDictionary();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{t.loading.users}</p>}>
      <Users searchParams={searchParams} />
    </Suspense>
  );
}

// API отдаёт всех пользователей одним списком, поэтому поиск — здесь, по имени и почте.
async function Users({ searchParams }: Pick<PageProps<"/[lang]/admin/users">, "searchParams">) {
  const { q } = await searchParams;
  const query = typeof q === "string" ? q.trim() : "";
  const locale = await pageLocale();
  const t = (await pageDictionary()).admin.users;

  const api = await userApi();
  const [users, roles, currentUser] = await Promise.all([api.GET("/api/users"), api.GET("/api/roles"), getCurrentUser()]);
  // proxy.ts уже увёл гостей без cookie, здесь отсеиваются просроченные токены и заблокированные аккаунты.
  if (users.response.status === 401) redirect("/login?returnTo=/admin/users");
  if (users.response.status === 403) return <NoAccess adminsOnly />;
  const allUsers = users.data ?? failed(users.response);
  const allRoles = roles.data ?? failed(roles.response);

  const needle = query.toLocaleLowerCase("ru");
  const found = needle
    ? allUsers.filter((user) => `${user.name} ${user.email}`.toLocaleLowerCase("ru").includes(needle))
    : allUsers;
  const blockedCount = allUsers.filter((user) => user.blockedAt).length;

  return (
    <div className="flex flex-col gap-4">
      <Form action="/admin/users" className="flex gap-2">
        <Input key={query} name="q" defaultValue={query} placeholder={t.searchPlaceholder} aria-label={t.searchLabel} className="max-w-xs" />
        <Button type="submit" variant="outline">{t.search}</Button>
      </Form>

      <p className="text-sm text-muted-foreground">
        {t.summary(allUsers.length, blockedCount, query ? found.length : null)} {t.hint}
      </p>

      {found.length === 0 && <p className="text-muted-foreground">{t.nothingFound}</p>}
      {found.map((user) => (
        <UserCard key={user.id} user={user} roles={allRoles} isSelf={user.id === currentUser?.id} locale={locale} />
      ))}
    </div>
  );
}

function UserCard({ user, roles, isSelf, locale }: { user: UserViewModel; roles: RoleViewModel[]; isSelf: boolean; locale: Locale }) {
  const t = getDictionary(locale).admin.users;
  const roleIds = user.roles.flatMap((role) => (role.id === null ? [] : [role.id]));

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex flex-wrap items-baseline gap-x-3">
          <span>{user.name}</span>
          {isSelf && <span className="text-sm font-normal text-muted-foreground">{t.you}</span>}
          {user.blockedAt && (
            <span className="text-sm font-normal text-destructive">{t.blockedSince(formatDate(user.blockedAt, locale))}</span>
          )}
        </CardTitle>
        <CardDescription className="break-all">
          {user.email} · {t.since(formatDate(user.createdAt, locale))}
        </CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        <p className="flex flex-wrap gap-x-4 gap-y-1">
          <span>{user.roles.length > 0 ? user.roles.map((role) => roleLabel(role.title, locale)).join(", ") : t.noRoles}</span>
          {user.reviewerId && (
            <Link href={`/reviewers/${user.reviewerId}`} className="underline underline-offset-4">
              {t.reviewerProfile(user.reviewerName ?? "")}
            </Link>
          )}
        </p>
        {/* Себя менять здесь нельзя: можно лишиться доступа к разделу. API и сам не даёт заблокировать себя.
            key пересоздаёт форму, когда роли или блокировка изменились: иначе в скрытой странице (Activity) остались бы старые отметки. */}
        {!isSelf && user.id && (
          <UserModeration
            key={`${roleIds.join(",")}|${user.blockedAt ?? ""}`}
            action={moderateUser.bind(null, user.id, user.reviewerId)}
            roles={roles}
            userRoleIds={roleIds}
            blocked={!!user.blockedAt}
          />
        )}
      </CardContent>
    </Card>
  );
}
