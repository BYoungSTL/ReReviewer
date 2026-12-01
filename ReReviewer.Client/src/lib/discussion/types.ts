// Как VoteType в API.
export type Vote = "Like" | "Dislike";

export type Votes = {
  likeCount: number;
  dislikeCount: number;
  myVote: string | null;
};

// Ответ Server Action обсуждения. signIn — токена нет или он истёк: нужно войти.
export type ActionResult<T> = { ok: true; data: T } | { ok: false; error: string; signIn: boolean };

// Как MaxTextLength в ReviewCommentAppService.
export const MAX_COMMENT_LENGTH = 2000;

// Что станет с голосами, если проголосовать: показывается сразу, не дожидаясь ответа API. vote = null снимает голос.
export function withVote<T extends Votes>(votes: T, vote: Vote | null): T {
  const change = (type: Vote) =>
    (vote === type ? 1 : 0) - (votes.myVote === type ? 1 : 0);

  return {
    ...votes,
    likeCount: votes.likeCount + change("Like"),
    dislikeCount: votes.dislikeCount + change("Dislike"),
    myVote: vote,
  };
}
