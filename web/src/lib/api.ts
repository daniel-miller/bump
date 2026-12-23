// Where the API answers. Call sites carry resource paths only ("/status", not
// "/api/status"): the mount point belongs here, in one place, because it is a
// property of the deployment rather than of the route. Deployed, the API is an
// IIS child application at /api on the SPA's own hostname; in development the
// Vite proxy forwards /api and the API strips it. Set VITE_API_BASE_URL only to
// point a build at an API mounted somewhere else.
export const apiBase = (import.meta.env.VITE_API_BASE_URL ?? "/api") as string;

/** Where the browser goes to sign in. A page it visits, not a request this app makes. */
export const signInUrl = `${apiBase}/auth/sign-in`;

export class ApiError extends Error {
  status: number;
  problem?: unknown;
  constructor(status: number, message: string, problem?: unknown) {
    super(message);
    this.status = status;
    this.problem = problem;
  }
}

/**
 * The reason to show a person for a failed call. ApiError's message is the
 * HTTP status text ("Conflict"), which names the failure without explaining
 * it; the problem body's detail does.
 */
export function problemMessage(err: unknown): string {
  if (err instanceof ApiError) {
    const problem = err.problem as { title?: string; detail?: string } | undefined;
    return problem?.detail ?? problem?.title ?? err.message;
  }
  return (err as Error).message;
}

export async function api<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  if (!headers.has("Accept")) headers.set("Accept", "application/json");
  if (init.body && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }
  // The API makes no change with an operator's session unless this header is there. Another
  // site cannot add it to a request it starts in this browser, so the session cannot be borrowed.
  if ((init.method ?? "GET").toUpperCase() !== "GET") headers.set("X-Bump-Request", "1");

  const res = await fetch(apiBase + path, {
    ...init,
    credentials: "include",
    headers,
  });
  if (res.status === 204) return undefined as T;
  const contentType = res.headers.get("content-type") ?? "";
  if (!res.ok) {
    let problem: unknown = undefined;
    if (contentType.includes("json")) {
      try {
        problem = await res.json();
      } catch {
        /* ignore */
      }
    }
    throw new ApiError(res.status, res.statusText, problem);
  }
  if (contentType.includes("json")) return (await res.json()) as T;
  return (await res.text()) as unknown as T;
}
