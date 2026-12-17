-- Seed an example owner theme, for the board served at status.acme.example.
-- Every token the theme accepts is here. Colors must be hex or rgb: the SPA
-- drops any other value, so a bad row cannot inject CSS. Leave a token out to
-- keep Bump's own.
--
-- A theme can also name a logo and a favicon, as paths on the Bump site such as
-- "logo": "/themes/acme/logo.svg" and "favicon": "/themes/acme/favicon-32.png".
-- build/build.ps1 copies a deployment's own themes folder to /themes/.

UPDATE owner
   SET owner_theme = '{
         "font": "inter",
         "radius": { "card": "12px", "badge": "9999px" },
         "light": {
           "background": "#f8fafc",
           "foreground": "#1e293b",
           "foreground-strong": "#0f172a",
           "link": "#0f766e",
           "muted": "#f1f5f9",
           "muted-foreground": "#64748b",
           "border": "#e2e8f0",
           "card": "#ffffff",
           "card-foreground": "#1e293b",
           "primary": "#0f766e",
           "primary-foreground": "#ffffff",
           "success": "#16a34a",
           "warning": "#f59e0b",
           "danger": "#dc2626"
         },
         "dark": {
           "background": "#0b1120",
           "foreground": "#cbd5e1",
           "foreground-strong": "#f1f5f9",
           "link": "#5eead4",
           "muted": "#1e293b",
           "muted-foreground": "#94a3b8",
           "border": "#334155",
           "card": "#0f172a",
           "card-foreground": "#cbd5e1",
           "primary": "#5eead4",
           "primary-foreground": "#0b1120",
           "success": "#22c55e",
           "warning": "#fbbf24",
           "danger": "#f87171"
         }
       }'::jsonb,
       owner_updated_at = now()
 WHERE lower(owner_host) = 'status.acme.example';
