import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { AuthCard } from "@/components/auth-card";
import { AuthForm } from "@/components/auth-form";
import { register } from "@/lib/auth/actions";
import { pageDictionary } from "@/lib/i18n/server";

export async function generateMetadata(): Promise<Metadata> {
  const t = (await pageDictionary()).auth;

  return {
    title: t.register.title,
    robots: { index: false },
  };
}

export default async function RegisterPage() {
  const t = (await pageDictionary()).auth;

  return (
    <AuthCard
      title={t.register.title}
      description={t.register.description}
      footer={<span>{t.register.haveAccount} <Link href="/login" className="underline underline-offset-4">{t.register.loginLink}</Link></span>}
    >
      <Suspense>
        <AuthForm
          action={register}
          submitLabel={t.register.submit}
          pendingLabel={t.register.pending}
          fields={[
            { name: "name", label: t.name, type: "text", autoComplete: "nickname" },
            { name: "email", label: t.email, type: "email", autoComplete: "email" },
            // Как в UserAppService: пароль не короче 8 символов.
            { name: "password", label: t.password, type: "password", autoComplete: "new-password", minLength: 8 },
          ]}
        />
      </Suspense>
    </AuthCard>
  );
}
