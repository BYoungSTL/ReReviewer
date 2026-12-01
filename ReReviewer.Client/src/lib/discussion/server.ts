import "server-only";
import { userApi } from "@/lib/api/client";
import type { ReviewReactionsViewModel } from "@/lib/api/schema";

// Голоса и число комментариев отзывов, с голосом вошедшего. Без кэша: они меняются часто и у каждого свои, а сами отзывы
// кэшируются отдельно (lib/api/public.ts). Неопубликованных отзывов в ответе нет. Просроченный токен API здесь считает
// гостем, а при сбое страница показывается без обсуждений: отзывы важнее.
export async function getReactions(reviewIds: (string | null)[]): Promise<ReviewReactionsViewModel[]> {
  const ids = reviewIds.filter((id) => id !== null);
  if (ids.length === 0) return [];

  try {
    const api = await userApi();
    const { data } = await api.GET("/api/reviews/reactions", { params: { query: { reviewIds: ids } } });

    return data ?? [];
  } catch {
    return [];
  }
}
