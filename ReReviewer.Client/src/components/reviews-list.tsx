"use client";

import { useInfiniteQuery, useQueryClient, type InfiniteData } from "@tanstack/react-query";
import { ReviewCard } from "@/components/review-card";
import { ReviewDiscussion, type ReactionsUpdate } from "@/components/review-discussion";
import { Button } from "@/components/ui/button";
import { browserApi } from "@/lib/api/browser";
import type { PagedViewModelOfReviewViewModel, ReviewReactionsViewModel } from "@/lib/api/schema";
import { loadReactions } from "@/lib/discussion/actions";
import { useDictionary, useLocale } from "@/lib/i18n/provider";
import type { Sort } from "@/lib/sort";

// Чьи опубликованные отзывы: об обзорщике (на его странице) или написанные пользователем (на странице пользователя).
// У отзывов пользователя в карточке показывается обзорщик, о котором отзыв, у отзывов об обзорщике — автор.
export type ReviewsSource = { kind: "reviewer" | "user"; id: string };

type Page = PagedViewModelOfReviewViewModel & { reactions: ReviewReactionsViewModel[] };

// Первая страница приходит с сервера (её видят поисковики), следующие подгружаются в браузере
// через BFF-прокси по кнопке «Показать ещё». Голоса и число комментариев — отдельно от отзывов: отзывы кэшируются,
// а голоса нет. firstReactions — для первой страницы, для следующих их загружает Server Action (нужен токен).
// sort — порядок, в котором сервер отдал первую страницу (из адреса). viewerId — вошедший пользователь, null — гость.
export function ReviewsList({ source, firstPage, firstReactions, sort, viewerId }: {
  source: ReviewsSource;
  firstPage: PagedViewModelOfReviewViewModel;
  firstReactions: ReviewReactionsViewModel[];
  sort: Sort;
  viewerId: string | null;
}) {
  const queryClient = useQueryClient();
  // Первая страница входит в ключ, потому что initialData применяется только к новой записи кэша. Иначе при возврате
  // на страницу свежие данные с сервера игнорировались бы, и, например, снятый после правки отзыв оставался бы в списке.
  // viewerId — потому что в реакциях следующих страниц голос вошедшего.
  const queryKey = [source.kind, source.id, "reviews", sort, viewerId, firstPage];
  const { data, fetchNextPage, hasNextPage, isFetchingNextPage, isError } = useInfiniteQuery({
    queryKey,
    queryFn: async ({ pageParam }): Promise<Page> => {
      const params = { params: { path: { id: source.id }, query: { page: pageParam, pageSize: firstPage.pageSize, sort } } };
      const { data, response } = source.kind === "reviewer"
        ? await browserApi.GET("/api/reviewers/{id}/reviews", params)
        : await browserApi.GET("/api/users/{id}/reviews", params);
      if (!data) throw new Error(`Failed to load reviews: ${response.status}`);

      return { ...data, reactions: await loadReactions(data.items.flatMap((review) => review.id ?? [])) };
    },
    initialPageParam: 1,
    initialData: { pages: [{ ...firstPage, reactions: [] }], pageParams: [1] },
    getNextPageParam: (last) => (last.page < last.totalPages ? last.page + 1 : undefined),
  });

  const locale = useLocale();
  const t = useDictionary().reviewsList;

  // Пока листали, порядок мог измениться (новый отзыв, лайки), и отзыв с одной страницы пришёл бы ещё раз на следующей.
  const reviews = [...new Map(data.pages.flatMap((page) => page.items).map((review) => [review.id, review])).values()];
  if (reviews.length === 0)
    return <p className="text-muted-foreground">{t.empty}</p>;

  // Реакции первой страницы — всегда из свежего ответа сервера, а не из кэша запроса: ключ от них не зависит.
  const reactions = new Map([...data.pages.flatMap((page) => page.reactions), ...firstReactions].map((r) => [r.reviewId, r]));

  // Проголосовали на подгруженной странице: без этого, вернувшись на вкладку, пользователь увидел бы прежний голос.
  const remember = (reviewId: string, update: ReactionsUpdate) =>
    queryClient.setQueryData<InfiniteData<Page, number>>(queryKey, (current) => current && {
      ...current,
      pages: current.pages.map((page) => ({
        ...page,
        reactions: page.reactions.map((r) => (r.reviewId === reviewId ? update(r) : r)),
      })),
    });

  return (
    <div className="flex flex-col gap-4">
      {reviews.map((review) => {
        // Нет реакций — отзыв уже не опубликован (список из кэша отстал) или API не ответил: обсуждения у него нет.
        const found = review.id === null ? undefined : reactions.get(review.id);

        return (
          <ReviewCard key={review.id} review={review} showReviewer={source.kind === "user"} locale={locale}>
            {found && (
              <ReviewDiscussion
                key={viewerId}
                reactions={found}
                authorId={review.userId}
                viewerId={viewerId}
                // В отзывах пользователя карточка показывает обзорщика, а аватарка автора — в шапке страницы.
                avatarShown={source.kind === "reviewer" && review.userAvatarUpdatedAt !== null}
                onChange={remember}
              />
            )}
          </ReviewCard>
        );
      })}
      {isError && <p className="text-sm text-destructive">{t.loadFailed}</p>}
      {hasNextPage && (
        <Button variant="outline" className="self-center" disabled={isFetchingNextPage} onClick={() => fetchNextPage()}>
          {isFetchingNextPage ? t.loading : t.more}
        </Button>
      )}
    </div>
  );
}
