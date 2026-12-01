"use client";

import { useRouter } from "next/navigation";

// Вход с возвратом на эту же страницу, вместе с параметрами адреса (например, вкладкой ?tab=written).
export function useSignIn() {
  const router = useRouter();

  return () => router.push(`/login?returnTo=${encodeURIComponent(window.location.pathname + window.location.search)}`);
}
