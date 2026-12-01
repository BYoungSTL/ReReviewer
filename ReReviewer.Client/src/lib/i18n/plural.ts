// "1 отзыв", "3 отзыва", "5 отзывов".
export function pluralize(count: number, one: string, few: string, many: string) {
  const mod10 = count % 10;
  const mod100 = count % 100;
  if (mod10 === 1 && mod100 !== 11) return one;
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return few;

  return many;
}

// "1 review", "5 reviews".
export const pluralizeEn = (count: number, one: string, many: string) =>
  count === 1 ? one : many;
