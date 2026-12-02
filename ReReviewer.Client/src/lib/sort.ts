// Порядок отзывов и комментариев. API принимает те же значения в ?sort=, без него — новые сверху.
// likes — больше лайков сверху (дизлайки не вычитаются), среди равных — новые.
export const SORTS = ["newest", "oldest", "likes"] as const;

export type Sort = (typeof SORTS)[number];

export const DEFAULT_SORT: Sort = "newest";

export const isSort = (value: unknown): value is Sort =>
  SORTS.some((sort) => sort === value);

// Из адреса страницы может прийти что угодно: неизвестное значение — порядок по умолчанию.
export const parseSort = (value: unknown): Sort =>
  isSort(value) ? value : DEFAULT_SORT;

// Адреса страницы со списком в каждом порядке. query — остальные параметры адреса (например, вкладка).
// Порядок по умолчанию в адрес не попадает: у страницы один адрес без лишнего ?sort=newest.
export function sortHrefs(path: string, query: Record<string, string> = {}): Record<Sort, string> {
  const href = (sort: Sort) => {
    const search = new URLSearchParams(sort === DEFAULT_SORT ? query : { ...query, sort }).toString();

    return search ? `${path}?${search}` : path;
  };

  return { newest: href("newest"), oldest: href("oldest"), likes: href("likes") };
}
