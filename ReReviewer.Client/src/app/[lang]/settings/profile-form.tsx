"use client";

import Link from "next/link";
import { useActionState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useDictionary } from "@/lib/i18n/provider";
import { updateProfile } from "@/lib/settings/actions";
import { FormMessage } from "./form-message";

// После сохранения страница передаёт новые name и email, и React подставляет их в поля при сбросе формы.
// Аккаунт, привязанный к профилю обзорщика, виден на сайте под именем профиля: его меняют в редактировании профиля,
// а имя аккаунта уходит в API скрытым полем без изменений.
export function ProfileForm({ name, email, reviewer }: {
  name: string;
  email: string;
  reviewer: { id: string; name: string } | null;
}) {
  const [state, formAction, pending] = useActionState(updateProfile, undefined);
  const t = useDictionary();
  const profile = t.settings.profileForm;

  return (
    <form action={formAction} className="flex flex-col gap-4">
      <FormMessage error={state?.error} success={state?.success} />
      {reviewer ? (
        <div className="flex flex-col gap-1">
          <span className="text-sm font-medium">{profile.siteName}</span>
          <p className="font-semibold">{reviewer.name}</p>
          <p className="text-sm text-muted-foreground">
            {profile.linkedBefore}
            <Link href={`/reviewers/${reviewer.id}/edit`} className="text-primary underline-offset-4 hover:underline">{profile.linkedLink}</Link>.
          </p>
          <input type="hidden" name="name" value={name} />
        </div>
      ) : (
        <div className="flex flex-col gap-2">
          <Label htmlFor="name">{profile.name}</Label>
          <Input id="name" name="name" required maxLength={100} autoComplete="nickname" defaultValue={state?.values?.name ?? name} className="h-11" />
        </div>
      )}
      <div className="flex flex-col gap-2">
        <Label htmlFor="email">{profile.email}</Label>
        <Input id="email" name="email" type="email" required autoComplete="email" defaultValue={state?.values?.email ?? email} className="h-11" />
      </div>
      <div className="flex flex-col gap-2">
        <Label htmlFor="profile-password">{profile.currentPassword}</Label>
        <Input id="profile-password" name="currentPassword" type="password" autoComplete="current-password" className="h-11" />
        <p className="text-sm text-muted-foreground">{profile.currentPasswordHint}</p>
      </div>
      <Button type="submit" disabled={pending} className="self-start">{pending ? t.common.saving : t.common.save}</Button>
    </form>
  );
}
