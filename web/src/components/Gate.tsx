import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useSignOut } from "@/hooks/useSignOut";
import { signInUrl } from "@/lib/api";
import type { Session } from "@/lib/types";

/** The whole page for someone who cannot see the app: signed out, or signed in without access. */
export function Gate({ session }: { session: Session | null }) {
  const signOut = useSignOut();

  return (
    <main className="flex min-h-screen items-center justify-center p-8">
      <Card className="w-full max-w-sm">
        <CardHeader>
          <CardTitle className="text-xl">Bump</CardTitle>
        </CardHeader>
        <CardContent className="space-y-4">
          {session === null ? (
            <>
              <p className="text-muted-foreground text-sm">
                Sign in to see the apps, services and problems Bump is watching.
              </p>
              <Button asChild className="w-full">
                <a href={signInUrl}>Sign in</a>
              </Button>
            </>
          ) : (
            <>
              <p className="text-sm">
                You are signed in as <span className="font-medium">{session.email}</span>, and that
                address does not have access to Bump.
              </p>
              <p className="text-muted-foreground text-sm">
                Ask an operator to add it to the list.
              </p>
              <Button variant="outline" className="w-full" onClick={() => void signOut()}>
                Sign out
              </Button>
            </>
          )}
        </CardContent>
      </Card>
    </main>
  );
}
