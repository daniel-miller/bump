export type ServiceStatus = "operational" | "degraded" | "down";

export interface Kpi {
  label: string;
  value: string;
  subtitle: string;
  trend: "up" | "down";
}

export interface ServicePayload {
  handle: string;
  name: string;
  owner: string;
  environment: string;
  url: string;
  paused: boolean;
  status: ServiceStatus;
  latencyMs: number;
  uptime: number;
  history: ServiceStatus[];
  lastOutageAt: string | null;
}

export interface OutagePayload {
  id: number;
  serviceHandle: string | null;
  title: string;
  status: "investigating" | "identified" | "monitoring" | "resolved";
  startedAt: string;
  resolvedAt: string | null;
  updates: { ts: string; msg: string; status: string }[];
}

export interface OwnerSummary {
  handle: string;
  name: string;
}

export interface AnnouncementPayload {
  id: number;
  title: string;
  type: "info" | "warning" | "maintenance";
  content: string;
  publishAt: string;
  autoHideAt: string | null;
}

export interface StatusResponse {
  overall: ServiceStatus;
  updatedAt: string;
  owner: OwnerSummary | null;
  kpis: { operational: Kpi; uptime: Kpi; latency: Kpi; outages: Kpi; problems: Kpi };
  trend: {
    date: string;
    label: string;
    outages: number;
    uptime: number;
    latencyMs: number;
    requests: number;
  }[];
  problemsTrend: { date: string; label: string; count: number }[];
  services: ServicePayload[];
  outages: OutagePayload[];
  announcements: AnnouncementPayload[];
}

export interface Session {
  email: string;
  /** The company signed in with. Empty for a workstation's own sign-in. */
  company: string;
  /** Whether the person is on the list, and so sees everything. No access otherwise. */
  isOperator: boolean;
  environment: string;
}
