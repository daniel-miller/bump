import { useQueryClient } from "@tanstack/react-query";
import { api } from "@/lib/api";

/** Ends the session in this browser and leaves for the sign-in page. */
export function useSignOut() {
  const queryClient = useQueryClient();

  return async () => {
    await api<void>("/auth/sign-out", { method: "POST" });
    queryClient.clear();
    window.location.assign("/dashboard");
  };
}
