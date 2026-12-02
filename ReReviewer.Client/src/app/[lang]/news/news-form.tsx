"use client";

import { cn } from "cn";
import { ImagePlus, X } from "lucide-react";
import Link from "next/link";
import { startTransition, useActionState, useId, useRef, useState, type ChangeEvent, type FormEvent } from "react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { useDictionary } from "@/lib/i18n/provider";
import { saveNews } from "@/lib/news/actions";

// Пределы — как в API (NewsAppService).
const MAX_TITLE_LENGTH = 200;
const MAX_TEXT_LENGTH = 20000;

// Обложка уменьшается в браузере: на сервер уходит несколько сотен килобайт, а не снимок с телефона на 10 МБ.
// Предел — меньше, чем у API (1 МБ): у Server Action весь запрос вместе с текстами не больше 1 МБ.
const MAX_COVER_WIDTH = 1600;
const MAX_COVER_HEIGHT = 1200;
const MAX_COVER_BYTES = 800 * 1024;

export type NewsFormArticle = {
  id: string;
  title: string;
  titleEn: string | null;
  text: string;
  textEn: string | null;
  coverUrl: string | null;
};

type Picked = { blob: Blob; preview: string };

// Новая новость (article = null) или правка существующей. Поля не управляются React: после ошибки введённое остаётся,
// потому что форма отправляется из onSubmit, а не через action (тот очистил бы поля). Успех Server Action уводит
// на страницу новости. Next.js хранит покинутую страницу скрытой вместе с полями, поэтому страницы дают форме key:
// правке — версию новости, новой — свой на каждый заход.
export function NewsForm({ article }: { article: NewsFormArticle | null }) {
  const { common, newsForm: t } = useDictionary();
  const id = useId();
  const [state, formAction, saving] = useActionState(saveNews.bind(null, article?.id ?? null), undefined);
  const [picked, setPicked] = useState<Picked | null>(null);
  const [coverRemoved, setCoverRemoved] = useState(false);
  const [preparing, setPreparing] = useState(false);
  const [pickError, setPickError] = useState<string | null>(null);
  const coverButtons = useRef<HTMLDivElement>(null);

  // Нажатая кнопка обложки исчезает («Убрать» ↔ «Вернуть»): фокус переходит на первую кнопку этой группы,
  // а не теряется.
  const focusCoverButtons = () =>
    requestAnimationFrame(() => coverButtons.current?.querySelector<HTMLElement>("input, button")?.focus());

  async function pick(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) return;

    setPreparing(true);
    try {
      setPicked(await shrinkImage(file));
      setPickError(null);
    } catch (error) {
      setPickError(error instanceof CoverTooLarge ? t.tooLarge : t.readFailed);
    } finally {
      setPreparing(false);
    }
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (saving || preparing) return;

    const form = new FormData(event.currentTarget);
    if (picked) form.set("cover", picked.blob, picked.blob.type === "image/webp" ? "cover.webp" : "cover.jpg");
    else if (coverRemoved) form.set("removeCover", "true");
    startTransition(() => formAction(form));
  }

  const existingCover = coverRemoved ? null : article?.coverUrl ?? null;
  const shownCover = picked?.preview ?? existingCover;
  const error = pickError ?? state?.error;

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-6 rounded-3xl border bg-card p-6">
      <div className="flex flex-col gap-2">
        <Label htmlFor={`${id}-title`}>{t.title}</Label>
        <Input id={`${id}-title`} name="title" required maxLength={MAX_TITLE_LENGTH} defaultValue={article?.title} className="h-11" />
      </div>

      <div className="flex flex-col gap-2">
        <Label htmlFor={`${id}-text`}>{t.text}</Label>
        <Textarea
          id={`${id}-text`}
          name="text"
          required
          maxLength={MAX_TEXT_LENGTH}
          defaultValue={article?.text}
          aria-describedby={`${id}-text-hint`}
          className="min-h-56 max-h-[70vh]"
        />
        <p id={`${id}-text-hint`} className="text-sm text-muted-foreground">{t.textHint}</p>
      </div>

      <fieldset className="flex flex-col gap-4 rounded-2xl border p-4 sm:p-5">
        <legend className="px-1 font-semibold">{t.english}</legend>
        <p className="-mt-2 text-sm text-muted-foreground">{t.englishHint}</p>
        <div className="flex flex-col gap-2">
          <Label htmlFor={`${id}-titleEn`}>{t.titleEn}</Label>
          <Input id={`${id}-titleEn`} name="titleEn" lang="en" maxLength={MAX_TITLE_LENGTH} defaultValue={article?.titleEn ?? undefined} className="h-11" />
        </div>
        <div className="flex flex-col gap-2">
          <Label htmlFor={`${id}-textEn`}>{t.textEn}</Label>
          <Textarea id={`${id}-textEn`} name="textEn" lang="en" maxLength={MAX_TEXT_LENGTH} defaultValue={article?.textEn ?? undefined} className="min-h-40 max-h-[70vh]" />
        </div>
      </fieldset>

      <div className="flex flex-col gap-3">
        <span id={`${id}-cover`} className="text-sm leading-none font-medium">{t.cover}</span>
        {shownCover && (
          // eslint-disable-next-line @next/next/no-img-element -- превью из data: URL или уже уменьшенная обложка через BFF
          <img src={shownCover} alt={t.coverAlt} className="aspect-video w-full max-w-md rounded-2xl bg-secondary object-cover" />
        )}
        {coverRemoved && !picked && <p className="text-sm text-muted-foreground">{t.coverRemoved}</p>}
        <div ref={coverButtons} role="group" aria-labelledby={`${id}-cover`} className="flex flex-wrap gap-2">
          <label className={cn(buttonVariants({ variant: "outline" }), "cursor-pointer gap-2 focus-within:ring-3 focus-within:ring-ring/50", preparing && "pointer-events-none opacity-50")}>
            <ImagePlus aria-hidden="true" className="size-4" />
            {preparing ? t.preparing : shownCover ? t.chooseOther : t.chooseCover}
            <input type="file" accept="image/png,image/jpeg,image/webp" className="sr-only" disabled={preparing} onChange={pick} />
          </label>
          {shownCover && (
            <Button
              type="button"
              variant="ghost"
              className="gap-2"
              onClick={() => {
                setPicked(null);
                setCoverRemoved(article?.coverUrl != null);
                focusCoverButtons();
              }}
            >
              <X aria-hidden="true" className="size-4" />
              {t.removeCover}
            </Button>
          )}
          {coverRemoved && !picked && (
            <Button
              type="button"
              variant="ghost"
              onClick={() => {
                setCoverRemoved(false);
                focusCoverButtons();
              }}
            >
              {t.restoreCover}
            </Button>
          )}
        </div>
        <p className="text-sm text-muted-foreground">{t.coverHint}</p>
      </div>

      {/* У кнопки, а не в начале длинной формы: иначе сообщение осталось бы за краем экрана. */}
      {error && (
        <Alert variant="destructive">
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}
      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={saving || preparing} className="h-11 px-5 font-bold">
          {saving ? common.saving : article ? common.save : t.publish}
        </Button>
        <Link href={article ? `/news/${article.id}` : "/news"} className={cn(buttonVariants({ variant: "ghost" }), "h-11")}>{common.cancel}</Link>
      </div>
    </form>
  );
}

class CoverTooLarge extends Error {}

// Уменьшает картинку так, чтобы она поместилась в 1600×1200, и кодирует в WebP, а где браузер не умеет WebP
// (Safari), — в JPEG на белом фоне. Если и так слишком велика, качество понижается.
async function shrinkImage(file: File): Promise<Picked> {
  const bitmap = await createImageBitmap(file);
  const scale = Math.min(1, MAX_COVER_WIDTH / bitmap.width, MAX_COVER_HEIGHT / bitmap.height);
  const canvas = document.createElement("canvas");
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  const context = canvas.getContext("2d");
  if (!context) throw new Error("Canvas is not available.");
  context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  bitmap.close();

  for (const quality of [0.85, 0.7, 0.55]) {
    let blob = await encode(canvas, "image/webp", quality);
    if (blob?.type !== "image/webp") blob = await encode(onWhite(canvas), "image/jpeg", quality);
    if (!blob) throw new Error("Image encoding failed.");
    if (blob.size <= MAX_COVER_BYTES) return { blob, preview: await dataUrl(blob) };
  }

  throw new CoverTooLarge();
}

// Превью — data: URL, а не blob:. Адрес blob: пришлось бы освобождать, а скрытая (Activity) страница
// с формой может вернуться, и превью тогда сломалось бы.
const dataUrl = (blob: Blob) =>
  new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result));
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(blob);
  });

const encode = (canvas: HTMLCanvasElement, type: string, quality: number) =>
  new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, type, quality));

// В JPEG нет прозрачности: без белого фона прозрачные места стали бы чёрными.
function onWhite(source: HTMLCanvasElement) {
  const canvas = document.createElement("canvas");
  canvas.width = source.width;
  canvas.height = source.height;
  const context = canvas.getContext("2d");
  if (!context) return source;

  context.fillStyle = "#fff";
  context.fillRect(0, 0, canvas.width, canvas.height);
  context.drawImage(source, 0, 0);

  return canvas;
}
