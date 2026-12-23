import {
  AppShell as Shell,
  ShellBody,
  ShellMain,
  Sidebar,
  SidebarBrand,
  SidebarNav,
  SidebarNavItem,
  SidebarSheet,
  SidebarTrigger,
  SkipLink,
  Topbar,
} from "@/components/ui/app-shell";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Gate } from "@/components/Gate";
import { useSession } from "@/hooks/useSession";
import { useSignOut } from "@/hooks/useSignOut";
import { useTheme } from "@/hooks/useTheme";
import { apiBase, problemMessage } from "@/lib/api";
import { Link, NavLink, Outlet } from "react-router";

const navItems = [
  { to: "/dashboard", label: "Dashboard", icon: "fa-gauge" },
  { to: "/problems", label: "Problems", icon: "fa-triangle-exclamation" },
  { to: "/services", label: "Services", icon: "fa-signal" },
  { to: "/outages", label: "Outages", icon: "fa-plug-circle-xmark" },
  { to: "/announcements", label: "Announcements", icon: "fa-bullhorn" },
  { to: "/apps", label: "Apps", icon: "fa-cube" },
  { to: "/environments", label: "Environments", icon: "fa-layer-group" },
  { to: "/servers", label: "Servers", icon: "fa-server" },
  { to: "/owners", label: "Owners", icon: "fa-building" },
];

// The same sidebar renders twice: beside the content from md up, and in the drawer below it.
function AppSidebar({ className }: { className?: string }) {
  return (
    <Sidebar className={className}>
      <SidebarBrand>
        <Link to="/dashboard">Bump</Link>
      </SidebarBrand>
      <SidebarNav>
        {navItems.map((n) => (
          <SidebarNavItem key={n.to} asChild icon={`fa-sharp fa-regular ${n.icon}`}>
            <NavLink to={n.to}>{n.label}</NavLink>
          </SidebarNavItem>
        ))}
      </SidebarNav>
    </Sidebar>
  );
}

function UserMenu({ email }: { email: string }) {
  const { theme, toggle } = useTheme();
  const signOut = useSignOut();

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" className="h-8 gap-1.5 px-2">
          <i className="fa-sharp fa-regular fa-circle-user" aria-hidden="true" />
          <span className="hidden max-w-40 truncate sm:inline">{email}</span>
          <i
            className="fa-sharp fa-regular fa-chevron-down text-xs opacity-60"
            aria-hidden="true"
          />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-56">
        <DropdownMenuLabel className="truncate font-medium">{email}</DropdownMenuLabel>
        <DropdownMenuSeparator />
        <DropdownMenuItem onSelect={toggle}>
          <i
            className={`fa-sharp fa-regular ${theme === "dark" ? "fa-sun" : "fa-moon"} fa-fw`}
            aria-hidden="true"
          />
          <span className="flex-1">
            {theme === "dark" ? "Switch to light mode" : "Switch to dark mode"}
          </span>
        </DropdownMenuItem>
        <DropdownMenuSeparator />
        <DropdownMenuItem onSelect={() => void signOut()}>
          <i className="fa-sharp fa-regular fa-arrow-right-from-bracket fa-fw" aria-hidden="true" />
          <span className="flex-1">Sign out</span>
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}

function HelpMenu() {
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" className="h-8 gap-1.5 px-2">
          <i className="fa-sharp fa-regular fa-circle-question" aria-hidden="true" />
          <span className="hidden sm:inline">Help</span>
          <i
            className="fa-sharp fa-regular fa-chevron-down text-xs opacity-60"
            aria-hidden="true"
          />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-56">
        <DropdownMenuItem asChild>
          <a href={`${apiBase}/swagger`} rel="noreferrer">
            <i className="fa-sharp fa-regular fa-book-open fa-fw" aria-hidden="true" />
            <span className="flex-1">API documentation</span>
          </a>
        </DropdownMenuItem>
        <DropdownMenuItem asChild>
          <Link to="/about">
            <i className="fa-sharp fa-regular fa-circle-info fa-fw" aria-hidden="true" />
            <span className="flex-1">About</span>
          </Link>
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}

export function AppShell() {
  const session = useSession();

  if (session.isPending) return <div className="text-muted-foreground p-8">Loading...</div>;
  if (session.isError)
    return (
      <div className="space-y-4 p-8">
        <p className="text-danger text-sm">
          Couldn't check your sign-in. {problemMessage(session.error)}
        </p>
        <Button variant="outline" onClick={() => void session.refetch()}>
          Try again
        </Button>
      </div>
    );
  if (!session.data?.isOperator) return <Gate session={session.data} />;

  return (
    <Shell>
      <SkipLink />

      <AppSidebar className="hidden md:flex" />
      <SidebarSheet>
        <AppSidebar />
      </SidebarSheet>

      <ShellBody>
        <Topbar>
          <SidebarTrigger />
          <Link to="/dashboard" className="text-lg font-bold md:hidden">
            Bump
          </Link>
          <div className="ml-auto flex items-center gap-1">
            <UserMenu email={session.data.email} />
            <HelpMenu />
          </div>
        </Topbar>
        <ShellMain>
          <Outlet />
        </ShellMain>
      </ShellBody>
    </Shell>
  );
}
