import { useEffect, useState } from "react";
import { Link } from "react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ApiError, api } from "@/lib/api";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ConfirmDialog } from "@/components/ui/confirm-dialog";
import { PageHeader } from "@/components/ui/page-header";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";

interface AppRecord {
  appKey: number;
  appHandle: string;
  appName: string;
  owner: string;
  aliases: string[];
  version: string;
  createdAt: string;
  updatedAt: string | null;
}

interface OwnerOption {
  ownerHandle: string;
  ownerName: string;
}

interface ProblemDetail {
  title?: string;
  detail?: string;
}

export function AppsPage() {
  const qc = useQueryClient();
  const {
    data = [],
    isLoading,
    isError,
  } = useQuery<AppRecord[]>({
    queryKey: ["admin", "apps"],
    queryFn: () => api<AppRecord[]>("/admin/apps"),
  });

  const [editing, setEditing] = useState<AppRecord | null>(null);

  return (
    <div className="space-y-4 p-6">
      <PageHeader title="Apps" />
      {isLoading && <div className="text-muted-foreground text-sm">Loading...</div>}
      {isError && (
        <div className="text-danger text-sm">Couldn't load apps. Try refreshing the page.</div>
      )}
      <div className="space-y-2">
        {data.map((a) => (
          <Card key={a.appKey}>
            <CardContent className="flex items-center justify-between p-3">
              <Link to={`/apps/${a.appHandle}`} className="group">
                <div className="font-medium group-hover:underline">{a.appName}</div>
                <div className="text-muted-foreground text-xs">
                  {a.appHandle} · {a.owner}
                </div>
              </Link>
              <div className="flex items-center gap-3">
                <span className="font-mono text-sm">{a.version}</span>
                <Button variant="outline" size="sm" onClick={() => setEditing(a)}>
                  Edit
                </Button>
              </div>
            </CardContent>
          </Card>
        ))}
        {!isLoading && data.length === 0 && (
          <div className="text-muted-foreground text-sm">No apps registered yet.</div>
        )}
      </div>

      <EditAppDialog
        app={editing}
        onClose={() => setEditing(null)}
        onSaved={async () => {
          setEditing(null);
          await qc.invalidateQueries({ queryKey: ["admin", "apps"] });
          // A rename changes the app handle every service row shows.
          await qc.invalidateQueries({ queryKey: ["services"] });
        }}
        onDeleted={async () => {
          setEditing(null);
          await qc.invalidateQueries({ queryKey: ["admin", "apps"] });
          // Deleting an app cascades its problem reports, so the problem
          // lists that join on it are stale too. (An app with services is
          // refused, so no service list changes.)
          await qc.invalidateQueries({ queryKey: ["problems"] });
        }}
      />
    </div>
  );
}

function parseVersion(version: string): [number, number, number] {
  const parts = version.split(".").map((p) => parseInt(p, 10));
  return [parts[0] ?? 0, parts[1] ?? 0, parts[2] ?? 0];
}

interface EditAppDialogProps {
  app: AppRecord | null;
  onClose: () => void;
  onSaved: () => void;
  onDeleted: () => void;
}

function EditAppDialog({ app, onClose, onSaved, onDeleted }: EditAppDialogProps) {
  const [handle, setHandle] = useState("");
  const [name, setName] = useState("");
  const [major, setMajor] = useState(0);
  const [minor, setMinor] = useState(0);
  const [patch, setPatch] = useState(0);
  const [owner, setOwner] = useState("");
  const [aliases, setAliases] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [confirmOpen, setConfirmOpen] = useState(false);

  const { data: owners = [] } = useQuery<OwnerOption[]>({
    queryKey: ["owners"],
    queryFn: () => api<OwnerOption[]>("/admin/owners"),
    enabled: app !== null,
  });

  useEffect(() => {
    if (app) {
      const [ma, mi, pa] = parseVersion(app.version);
      // Seeds the form when the app loads. Mounting the form in a keyed
      // child, with these as initial state, would let this rule pass.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setHandle(app.appHandle);
      setName(app.appName);
      setMajor(ma);
      setMinor(mi);
      setPatch(pa);
      setOwner(app.owner);
      setAliases(app.aliases.join(", "));
      setError(null);
      setConfirmOpen(false);
    }
  }, [app]);

  const showError = (err: unknown) => {
    if (err instanceof ApiError) {
      const problem = err.problem as ProblemDetail | undefined;
      setError(problem?.detail ?? problem?.title ?? err.message);
    } else {
      setError((err as Error).message);
    }
  };

  const save = useMutation({
    mutationFn: () => {
      if (!app) throw new Error("no app");
      return api<AppRecord>(`/admin/apps/${encodeURIComponent(app.appHandle)}`, {
        method: "PATCH",
        body: JSON.stringify({
          handle,
          name,
          major,
          minor,
          patch,
          owner,
          // Commas or spaces both separate; an empty field clears the list.
          aliases: aliases.split(/[\s,]+/).filter(Boolean),
        }),
      });
    },
    onSuccess: () => onSaved(),
    onError: showError,
  });

  // Deletes the persisted handle, not the edited one: an unsaved rename in the
  // form must not decide which row goes away.
  const remove = useMutation({
    mutationFn: () => {
      if (!app) throw new Error("no app");
      return api<void>(`/admin/apps/${encodeURIComponent(app.appHandle)}`, {
        method: "DELETE",
      });
    },
    onSuccess: () => onDeleted(),
    onError: showError,
  });

  const busy = save.isPending || remove.isPending;

  return (
    <>
      <Dialog
        open={app !== null}
        onOpenChange={(open) => {
          if (!open && !confirmOpen) onClose();
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Edit app</DialogTitle>
            <DialogDescription>
              Changing the handle renames the app's URL. Add the old handle as an alias to keep
              reporters that still send it working until they switch.
            </DialogDescription>
          </DialogHeader>

          <form
            className="space-y-3"
            onSubmit={(e) => {
              e.preventDefault();
              setError(null);
              save.mutate();
            }}
          >
            <div className="space-y-1">
              <Label htmlFor="edit-app-handle">Handle</Label>
              <Input
                id="edit-app-handle"
                value={handle}
                onChange={(e) => setHandle(e.target.value)}
                autoComplete="off"
                required
              />
            </div>
            <div className="space-y-1">
              <Label htmlFor="edit-app-name">Name</Label>
              <Input
                id="edit-app-name"
                value={name}
                onChange={(e) => setName(e.target.value)}
                autoComplete="off"
                required
              />
            </div>
            <div className="space-y-1">
              <Label htmlFor="edit-app-owner">Owner</Label>
              {/* Inside a form, Radix mirrors the value into a hidden native
                  select. Opened before the owner list loads, that select has
                  no matching option, resets to "", and reports it back as a
                  change. Owner cannot be cleared, so an empty value is noise. */}
              <Select value={owner} onValueChange={(v) => v && setOwner(v)}>
                <SelectTrigger id="edit-app-owner">
                  <SelectValue placeholder="Select owner" />
                </SelectTrigger>
                <SelectContent>
                  {owners.map((o) => (
                    <SelectItem key={o.ownerHandle} value={o.ownerHandle}>
                      <span className="font-mono">{o.ownerHandle}</span>
                      <span className="text-muted-foreground ml-2 text-xs">{o.ownerName}</span>
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-1">
              <Label htmlFor="edit-app-aliases">Aliases</Label>
              <Input
                id="edit-app-aliases"
                value={aliases}
                onChange={(e) => setAliases(e.target.value)}
                placeholder="Former handles, separated by commas"
                autoComplete="off"
                className="font-mono"
              />
            </div>
            <div className="grid grid-cols-3 gap-2">
              <div className="space-y-1">
                <Label htmlFor="edit-app-major">Major</Label>
                <Input
                  id="edit-app-major"
                  type="number"
                  min={0}
                  value={major}
                  onChange={(e) => setMajor(parseInt(e.target.value, 10) || 0)}
                />
              </div>
              <div className="space-y-1">
                <Label htmlFor="edit-app-minor">Minor</Label>
                <Input
                  id="edit-app-minor"
                  type="number"
                  min={0}
                  value={minor}
                  onChange={(e) => setMinor(parseInt(e.target.value, 10) || 0)}
                />
              </div>
              <div className="space-y-1">
                <Label htmlFor="edit-app-patch">Patch</Label>
                <Input
                  id="edit-app-patch"
                  type="number"
                  min={0}
                  value={patch}
                  onChange={(e) => setPatch(parseInt(e.target.value, 10) || 0)}
                />
              </div>
            </div>

            {error && <div className="text-danger text-sm">{error}</div>}

            <DialogFooter>
              <Button
                type="button"
                variant="destructive"
                className="mr-auto"
                onClick={() => setConfirmOpen(true)}
                disabled={busy}
              >
                {remove.isPending ? "Deleting..." : "Delete app"}
              </Button>
              <Button type="button" variant="outline" onClick={onClose} disabled={busy}>
                Cancel
              </Button>
              <Button type="submit" disabled={busy}>
                {save.isPending ? "Saving..." : "Save changes"}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      <ConfirmDialog
        open={confirmOpen}
        onOpenChange={setConfirmOpen}
        title="Delete app?"
        description={`"${app?.appName ?? ""}" will be removed permanently, along with every problem report filed against it. An app that still has services cannot be deleted; move them to another app first. This cannot be undone.`}
        confirmLabel="Delete app"
        busy={remove.isPending}
        onConfirm={() => {
          setConfirmOpen(false);
          setError(null);
          remove.mutate();
        }}
      />
    </>
  );
}
