// Как ReportTarget и ReportReason в API. Жалоба на пользователя — это жалоба на его аватарку, её id — Id пользователя.
export type ReportTarget = "Review" | "Comment" | "Avatar";

export type ReportSubject = { target: ReportTarget; id: string };

export const REPORT_REASONS = ["Spam", "Abuse", "Inappropriate", "Other"] as const;

export type ReportReason = (typeof REPORT_REASONS)[number];

// Как MaxTextLength в ReportAppService.
export const MAX_REPORT_LENGTH = 1000;
