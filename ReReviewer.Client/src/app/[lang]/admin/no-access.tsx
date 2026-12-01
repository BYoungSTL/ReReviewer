import { pageDictionary } from "@/lib/i18n/server";

// API ответил 403: роли не хватает. Роли записаны в токене, поэтому новая роль начинает действовать после повторного входа.
export async function NoAccess({ adminsOnly = false }: { adminsOnly?: boolean }) {
  const t = (await pageDictionary()).admin;

  return <p className="text-muted-foreground">{adminsOnly ? t.adminsOnly : t.staffOnly}</p>;
}
