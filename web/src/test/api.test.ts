import { afterEach, describe, expect, it, vi } from "vitest";
import { api, ApiError, problemMessage } from "@/lib/api";

describe("problemMessage", () => {
  it("prefers the problem detail over the status text", () => {
    const err = new ApiError(409, "Conflict", {
      title: "Handle already exists",
      detail: "Another service already has the handle 'acme-api'.",
    });
    expect(problemMessage(err)).toBe("Another service already has the handle 'acme-api'.");
  });

  it("falls back to the problem title", () => {
    expect(problemMessage(new ApiError(409, "Conflict", { title: "Handle already exists" }))).toBe(
      "Handle already exists",
    );
  });

  it("falls back to the status text when there is no problem body", () => {
    expect(problemMessage(new ApiError(502, "Bad Gateway"))).toBe("Bad Gateway");
  });

  it("reads a plain error's message", () => {
    expect(problemMessage(new Error("Network down"))).toBe("Network down");
  });
});

describe("api", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("marks a change, and only a change, as coming from the web app", async () => {
    const fetched = vi.fn(
      async (_url: string, _init: RequestInit) => new Response(null, { status: 204 }),
    );
    vi.stubGlobal("fetch", fetched);

    await api("/admin/outages", { method: "POST" });
    await api("/admin/outages");

    const sent = fetched.mock.calls.map(([, init]) =>
      new Headers(init.headers).get("X-Bump-Request"),
    );
    expect(sent).toEqual(["1", null]);
  });
});
