"use client";

import { useState } from "react";

// Обложка новости. Если картинка не загрузилась (например, её убрали, а адрес ещё остался в кэше списка),
// блока просто нет — без значка битой картинки. Подпись не нужна: рядом заголовок новости.
export function NewsCover({ src, className, lazy = false }: { src: string; className: string; lazy?: boolean }) {
  const [failed, setFailed] = useState<string | null>(null);
  if (failed === src) return null;

  return (
    // eslint-disable-next-line @next/next/no-img-element -- обложку уже уменьшила форма и отдаёт BFF, оптимизатор ей не нужен
    <img
      // Картинка с сервера может не загрузиться ещё до гидратации: тогда onError уже не сработает.
      ref={(image) => {
        if (image?.complete && image.naturalWidth === 0) setFailed(src);
      }}
      src={src}
      alt=""
      width={1600}
      height={900}
      loading={lazy ? "lazy" : undefined}
      onError={() => setFailed(src)}
      className={className}
    />
  );
}
