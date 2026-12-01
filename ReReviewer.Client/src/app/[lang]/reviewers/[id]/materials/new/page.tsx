import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { getGameOptions, getReviewer, isGuid } from "@/lib/api/public";
import { pageDictionary } from "@/lib/i18n/server";
import { MaterialSuggestionForm } from "./material-suggestion-form";

export async function generateMetadata(): Promise<Metadata> {
  const t = (await pageDictionary()).suggestMaterial;

  return {
    title: t.title,
    robots: { index: false },
  };
}

export default async function NewMaterialPage({ params }: PageProps<"/[lang]/reviewers/[id]/materials/new">) {
  const t = await pageDictionary();

  return (
    <Suspense fallback={<p className="text-muted-foreground">{t.loading.form}</p>}>
      <NewMaterial params={params} />
    </Suspense>
  );
}

// Сюда ведёт блок «Материалы» на странице обзорщика. В форме отзыва новый материал добавляют прямо в отзыв.
// Гостей без cookie proxy.ts уводит на вход; просроченный токен Server Action обработает при отправке.
async function NewMaterial({ params }: Pick<PageProps<"/[lang]/reviewers/[id]/materials/new">, "params">) {
  const { id } = await params;
  if (!isGuid(id)) notFound();

  const t = (await pageDictionary()).suggestMaterial;
  const [reviewer, games] = await Promise.all([getReviewer(id), getGameOptions()]);
  if (!reviewer) notFound();

  const profileLink = <Link href={`/reviewers/${id}`} className="text-primary underline-offset-4 hover:underline">{reviewer.fullName}</Link>;

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-6">
      <div className="flex flex-col gap-2">
        <h1 className="text-3xl leading-tight font-bold">{t.title}</h1>
        <p className="text-muted-foreground">
          {t.introBefore}{profileLink}{t.introAfter}
        </p>
      </div>
      <MaterialSuggestionForm reviewerId={id} games={games} />
    </div>
  );
}
