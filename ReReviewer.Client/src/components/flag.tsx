import type { ReactNode } from "react";
import type { Locale } from "@/lib/i18n/config";

// Флаги — встроенным SVG, а не эмодзи: Windows вместо эмодзи-флага показывает буквы «RU» и «GB».
// Без clipPath и id: флаг одного языка бывает на странице несколько раз, а id повторяться не должны.
const FLAGS: Record<Locale, { viewBox: string; shape: ReactNode }> = {
  ru: {
    viewBox: "0 0 60 40",
    shape: (
      <>
        <path fill="#fff" d="M0 0h60v40H0z" />
        <path fill="#0039a6" d="M0 13.33h60V40H0z" />
        <path fill="#d52b1e" d="M0 26.67h60V40H0z" />
      </>
    ),
  },
  // Флаг Великобритании: белый косой крест, красный — полосами вдоль диагоналей, поверх — прямой крест.
  en: {
    viewBox: "0 0 60 30",
    shape: (
      <>
        <path fill="#012169" d="M0 0h60v30H0z" />
        <path stroke="#fff" strokeWidth="6" d="M0 0l60 30M60 0L0 30" />
        <path
          fill="#c8102e"
          d="M0 0l30 15h-4.47L0 2.24zM60 30L30 15h4.47L60 27.76zM60 0L30 15v-2.24L55.53 0zM0 30l30-15v2.24L4.47 30z"
        />
        <path stroke="#fff" strokeWidth="10" d="M30 0v30M0 15h60" />
        <path stroke="#c8102e" strokeWidth="6" d="M30 0v30M0 15h60" />
      </>
    ),
  },
};

// Картинка декоративная: название языка всегда есть рядом или в подписи кнопки. У флагов разные пропорции, поэтому
// они вписываются в одинаковый прямоугольник 3:2 с обрезкой по краям (slice). Размер — через style: кнопки shadcn
// классом делают любой svg внутри себя квадратным, и флаг сплющился бы.
export function Flag({ locale }: { locale: Locale }) {
  const { viewBox, shape } = FLAGS[locale];

  return (
    <svg
      aria-hidden="true"
      viewBox={viewBox}
      preserveAspectRatio="xMidYMid slice"
      style={{ width: 21, height: 14 }}
      className="shrink-0 rounded-[3px]"
    >
      {shape}
    </svg>
  );
}
