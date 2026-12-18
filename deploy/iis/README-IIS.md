# Hosting the CRM Portal on IIS (one site, HTTPS)

The API and the Angular app run as **one IIS site**: the API serves the built Angular files, so the browser talks to
`https://<your-host>/` and `https://<your-host>/api/...` on the same address. That keeps the login cookie same-site
and needs no URL Rewrite module.

Status: the package and the published app were tested locally in Production mode. The IIS install script has **not**
been run on a machine yet (IIS was not installed where it was written), so run it once on a trial first.

## What you need

| Item | Notes |
|---|---|
| Windows with IIS permissions | Run the install script in an **elevated** PowerShell. |
| .NET 10 **Hosting Bundle** | Download "Hosting Bundle" for .NET 10 from the official Microsoft .NET download page and install it. Then run `iisreset`. |
| HTTPS certificate | Imported in *Local Computer > Personal*. You need its **thumbprint** and a DNS name that points at this machine. |
| SQL Server | Same SQL Express instance and `CrmPortalDb` as today (or another one). |
| Node.js + .NET 10 SDK | Only on the machine where you build the package (this PC already has both). |

## Steps

### 1. Build the package
```powershell
powershell -File deploy\iis\Build-IisPackage.ps1
```
Creates `deploy\iis\package` (API + Angular in `wwwroot`). It removes `appsettings.json` so no password is copied.

### 2. Install the Hosting Bundle and the certificate
Install the bundle, run `iisreset`, and import your certificate. Find the thumbprint with:
```powershell
Get-ChildItem Cert:\LocalMachine\My | Select-Object Thumbprint, Subject, NotAfter
```

### 3. Run the install script (elevated PowerShell)
```powershell
powershell -ExecutionPolicy Bypass -File deploy\iis\Install-CrmIis.ps1 `
    -HostName crm.yourcompany.com -CertThumbprint <thumbprint> -SqlServer "DESKTOP-VEG6HC3\SQLEXPRESS01"
```
It enables the IIS features, creates the application pool `CrmPool` (no managed code, never idles, so the reminder jobs
keep running), creates the site `CrmPortal` with HTTPS on 443, copies the files to `C:\inetpub\crm` and stores the settings
as app-pool environment variables, including a random JWT signing key. `ENABLE_LIVE_NOTIFICATIONS` stays `false`.

### 4. Give the app pool access to the database
The app signs in to SQL Server as the Windows identity of the pool, so no database password is stored anywhere.
Run in SSMS or `sqlcmd` as an administrator of the instance:
```sql
CREATE LOGIN [IIS APPPOOL\CrmPool] FROM WINDOWS;
USE CrmPortalDb;
CREATE USER [IIS APPPOOL\CrmPool] FOR LOGIN [IIS APPPOOL\CrmPool];
ALTER ROLE db_datareader ADD MEMBER [IIS APPPOOL\CrmPool];
ALTER ROLE db_datawriter ADD MEMBER [IIS APPPOOL\CrmPool];
ALTER ROLE db_ddladmin   ADD MEMBER [IIS APPPOOL\CrmPool];   -- the app applies its own migrations at startup
```
Take a database backup first. If the pool was already running, recycle it: `Restart-WebAppPool CrmPool`.

### 5. First visit
Browse to `https://<your-host>`. In Production the app does not create demo data, but it **does apply pending
migrations** to the database it is pointed at.

### 6. Change the demo passwords immediately
If you reuse your existing database, it still has the demo accounts (`admin@crm.com`, `rep1@crm.com`, `rep2@crm.com`)
with the well-known seed passwords. Sign in as the admin, change that password, reset or deactivate the two demo reps,
and create real users. Do this before anyone else can reach the site.

## Trial without a certificate (plain HTTP)
For a quick trial on this PC you can skip the certificate: leave out `-CertThumbprint`.
```powershell
powershell -ExecutionPolicy Bypass -File .\Install-CrmIis.ps1 -HostName localhost -SqlServer "DESKTOP-VEG6HC3\SQLEXPRESS01"
```
The site then listens on `http://localhost` (use `-HttpPort 8080` if port 80 is taken). The script sets the app-pool variable
`Security__AllowInsecureHttp=true`, which turns off the HTTPS redirect and HSTS and makes the login cookie non-Secure
(browsers refuse a Secure cookie over HTTP). The app logs a warning at startup.

**Risks:** passwords and the login cookie travel unencrypted. Use it only on this PC or a trusted internal network,
never over the internet, and change the demo passwords first. To move to HTTPS later, import a certificate and re-run
the script with `-CertThumbprint`; it switches the setting back to `false` and adds the HTTPS binding. The old HTTP
binding stays until you remove it in IIS Manager.

## Updating to a new version
Rebuild the package (step 1) and run the install script again with the same parameters. It puts the site offline briefly
(`app_offline.htm`), copies the new files, keeps the existing signing key and any extra settings you added, and restarts
the pool.

## Optional settings (app-pool environment variables)
Add in IIS Manager > Application Pools > CrmPool > Advanced Settings > Environment Variables... or edit through the script
by re-running it after adding them by hand (the script keeps extra variables).

| Variable | Purpose |
|---|---|
| `ENABLE_LIVE_NOTIFICATIONS` | `true` makes reminders really send. Leave `false` until SMTP is set up and tested. |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` | Outgoing email for reminders. |
| `REMINDER_DAILY_HOUR` | Hour (server time) of the daily overdue-invoice job; default 9. |

## Rolling back
Keep the previous `package` folder. Re-run the install script pointing `-PackagePath` at it. Database migrations are not
undone by this: restore the database backup if a migration must be reversed.

## Security notes
- Settings, including the signing key, live in IIS's `applicationHost.config`, readable by administrators only. Do not copy that file around.
- Only HTTPS is used for sign-in; the cookie is `Secure`, `HttpOnly` and `SameSite=Strict`, so keep the site on one host name.
- Keep Windows, IIS and the Hosting Bundle updated, and re-run `dotnet list package --vulnerable` before each release.
- Back up `CrmPortalDb` regularly. The audit log cannot be edited through the app, but a database backup is still your recovery path.
