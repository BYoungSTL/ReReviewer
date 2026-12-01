"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { buttonVariants } from "@/components/ui/button";
import { useDictionary } from "@/lib/i18n/provider";

export function AdminNav({ showUsers }: { showUsers: boolean }) {
  const pathname = usePathname();
  const t = useDictionary().admin.tabs;
  const tabs = [
    { href: "/admin/reviews", label: t.reviews },
    { href: "/admin/reports", label: t.reports },
    { href: "/admin/reviewers", label: t.reviewers },
    { href: "/admin/claims", label: t.claims },
    { href: "/admin/materials", label: t.materials },
    { href: "/admin/badges", label: t.badges },
    ...(showUsers ? [{ href: "/admin/users", label: t.users }] : []),
  ] as const;

  return (
    <nav className="flex flex-wrap gap-1 border-b pb-2">
      {tabs.map((tab) => {
        const active = pathname.startsWith(tab.href);

        return (
          <Link
            key={tab.href}
            href={tab.href}
            aria-current={active ? "page" : undefined}
            className={buttonVariants({ variant: active ? "secondary" : "ghost", size: "sm" })}
          >
            {tab.label}
          </Link>
        );
      })}
    </nav>
  );
}
