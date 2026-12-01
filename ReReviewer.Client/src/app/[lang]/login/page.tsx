import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { AuthCard } from "@/components/auth-card";
import { AuthForm } from "@/components/auth-form";
import { login } from "@/lib/auth/actions";
import { pageDictionary } from "@/lib/i18n/server";

export async function generateMetadata(): Promise<Metadata> {
  const t = (await pageDictionary()).auth;

  return {
    title: t.login.title,
    robots: { index: false },
  };
}

export default async function LoginPage() {
  const t = (await pageDictionary()).auth;

  return (
    <AuthCard
      title={t.login.title}
      description={t.login.description}
      footer={<span>{t.login.noAccount} <Link href="/register" className="underline underline-offset-4">{t.login.registerLink}</Link></span>}
    >
      {/* Форма читает ?returnTo из адреса, поэтому не входит в статическую оболочку. */}
      <Suspense>
        <AuthForm
          action={login}
          submitLabel={t.login.submit}
          pendingLabel={t.login.pending}
          fields={[
            { name: "email", label: t.email, type: "email", autoComplete: "email" },
            { name: "password", label: t.password, type: "password", autoComplete: "current-password" },
          ]}
        />
      </Suspense>
    </AuthCard>
  );
}
