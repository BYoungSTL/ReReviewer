"use client";

import { useState, type ReactNode } from "react";

// Картинка аватарки, а если она не загрузилась — fallback (инициалы). Например, аватарку удалил модератор, а её адрес
// ещё остался в токене владельца (шапка) или в кэше отзывов.
export function AvatarImage({ src, className, fallback }: { src: string; className: string; fallback: ReactNode }) {
  const [failed, setFailed] = useState<string | null>(null);
  if (failed === src) return fallback;

  return (
    // eslint-disable-next-line @next/next/no-img-element -- аватарка уже 256×256 и отдаётся через BFF, оптимизатор ей не нужен
    <img
      // Картинка с сервера может не загрузиться ещё до гидратации: тогда onError уже не сработает.
      ref={(image) => {
        if (image?.complete && image.naturalWidth === 0) setFailed(src);
      }}
      src={src}
      alt=""
      width={256}
      height={256}
      onError={() => setFailed(src)}
      className={className}
    />
  );
}
