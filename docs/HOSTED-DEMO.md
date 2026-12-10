# Release the hosted portfolio demo

The hosted demo uses a Render Free Docker web service and a separate Neon Free PostgreSQL project. Keep only fictional stock, requesters, and staff accounts in this project. The demo exposes the sign-in page publicly and reserves stockroom operations for provisioned staff.

## Provider setup

### Neon

1. Create a Free PostgreSQL project for the portfolio demo. Create an empty database called stockroom_demo. Copy the direct (unpooled) hostname from the connection dialog and use TLS with certificate and hostname validation for all connections.
2. As the database owner, connect to stockroom_demo using psql and create separate login roles with temporary generated passwords. Immediately reset each password in the Neon Console and use only the replacement credentials. This keeps the active passwords out of SQL statement history. [Neon roles](https://neon.com/docs/manage/roles#manage-roles-with-sql) · [TLS for psql](https://neon.com/docs/connect/connect-securely#connect-from-the-psql-client)

~~~sql
CREATE ROLE stockroom_demo_migrator LOGIN PASSWORD '<unique temporary password>';
CREATE ROLE stockroom_demo_app LOGIN PASSWORD '<different temporary password>';
GRANT CONNECT ON DATABASE stockroom_demo TO stockroom_demo_migrator, stockroom_demo_app;
GRANT CREATE ON DATABASE stockroom_demo TO stockroom_demo_migrator;
GRANT USAGE, CREATE ON SCHEMA public TO stockroom_demo_migrator;
~~~

3. Connect as stockroom_demo_migrator and give the runtime login access to app data. The migration history stays in public, where the app role receives no table grants. Configure database-owner access separately for recovery.

~~~sql
CREATE SCHEMA IF NOT EXISTS identity;
CREATE SCHEMA IF NOT EXISTS inventory;
GRANT USAGE ON SCHEMA identity, inventory TO stockroom_demo_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA identity TO stockroom_demo_app;
GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA inventory TO stockroom_demo_app;
GRANT USAGE ON ALL SEQUENCES IN SCHEMA identity, inventory TO stockroom_demo_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA identity
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO stockroom_demo_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA inventory
    GRANT SELECT, INSERT, UPDATE ON TABLES TO stockroom_demo_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA identity, inventory
    GRANT USAGE ON SEQUENCES TO stockroom_demo_app;
~~~

4. From a main revision with a successful Stockroom CI run, set Stockroom__TimeZone, then set ConnectionStrings__Stockroom in a local setup shell for the migrator. Use the Npgsql format below without embedding the password. Set PGPASSWORD temporarily using your secret manager or a masked prompt. Run dotnet tool restore and dotnet ef database update --project InventoryReservation.Web. Clear PGPASSWORD afterwards.

~~~text
Host=<direct Neon host>;Database=stockroom_demo;Username=stockroom_demo_migrator;SSL Mode=VerifyFull;Timeout=30
~~~

5. In that shell, switch to the stockroom_demo_app connection and password. Set STOCKROOM_STAFF_PASSWORD temporarily to a generated fictional account password. Run dotnet run --project InventoryReservation.Web --no-launch-profile -- --provision-staff demo-smoke@example.test. Use that account for the release check. Clear PGPASSWORD and STOCKROOM_STAFF_PASSWORD before closing the shell. Create another fictional account the same way if reviewers need access.

### Render

Create a Git-backed Docker **Web Service** on the **Free** plan. Select this repository, branch main, the repository root, and Dockerfile. Set **Auto-Deploy** to **Off** and disable pull request previews. Render starts an initial deployment when it creates the service, so finish the Neon migration and provisioning above and confirm green CI for the current main revision before creating it. Future releases use the workflow. [Render web services](https://render.com/docs/web-services) · [Exact-commit deployment](https://render.com/docs/deploys#deploying-a-specific-commit)

Set the following environment values in Render.

| Setting | Value |
| --- | --- |
| ASPNETCORE_ENVIRONMENT | Production |
| ASPNETCORE_URLS | http://0.0.0.0:10000 |
| PORT | 10000 |
| ASPNETCORE_FORWARDEDHEADERS_ENABLED | true |
| Stockroom__TimeZone | Asia/Bangkok, or the chosen demo zone |
| ConnectionStrings__Stockroom | Host=<direct Neon host>;Database=stockroom_demo;Username=stockroom_demo_app;Password=<runtime password>;SSL Mode=VerifyFull;Timeout=30 |

The forwarded-header setting is for the Render web service behind its managed TLS endpoint. Use only Render ingress and the assigned onrender.com HTTPS URL. Set the health-check path to /Identity/Account/Login. The release adds a real sign-in and Catalog check so a healthy login page alone cannot sign off a broken database connection. Sign in once and add fictional catalog items through the UI. The local setup command only seeds a local development database. [Render TLS](https://render.com/docs/tls) · [ASP.NET Core behind a proxy](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0) · [Npgsql TLS modes](https://www.npgsql.org/doc/security)

### GitHub

In repository **Settings → Environments**, create hosted-demo and restrict deployment branches to main. Use the following environment variables and secrets. Keep deployment credentials in that environment and the runtime database password in Render.

| Type | Name | Value |
| --- | --- | --- |
| Variable | RENDER_SERVICE_ID | The Render web service ID, starting with srv- |
| Variable | NEON_DEMO_HOST | The direct Neon demo hostname only |
| Variable | STOCKROOM_TIME_ZONE | The same named zone configured in Render |
| Secret | RENDER_API_KEY | A Render credential with service read and deploy permissions |
| Secret | NEON_DEMO_MIGRATION_PASSWORD | Password for stockroom_demo_migrator |
| Secret | DEMO_SMOKE_EMAIL | The provisioned fictional smoke account email |
| Secret | DEMO_SMOKE_PASSWORD | The fictional smoke account password |

## Release and recovery

1. Compare the candidate and live revisions, especially Migrations. Create a disposable Neon branch of the fictional demo, apply the candidate migrations there, and run the currently deployed revision against that branch before touching the live schema. Verify HTTPS sign-in, Catalog, and a stock write on the disposable environment with the old and candidate images. For the first release, record the fresh migration and signed-in smoke result in place of previous-version compatibility. Record the tested SHAs, branch, and results. Release additive compatible changes so the running revision can use the schema during deployment.
2. In GitHub **Actions → Release hosted demo → Run workflow**, select main, attest that the rehearsal was recorded, and leave rollback_commit blank. The workflow requires successful Stockroom CI for that exact commit. It applies migrations before requesting the Render deployment, waits for Render to report the requested commit live, checks HTTPS staff sign-in and Catalog, and records the SHA and Render deployment ID in the run summary. Use this workflow for all subsequent releases.
3. To roll back the app, enter the full SHA of a previously deployed, CI-verified revision on main whose compatibility with the current schema you rehearsed. The workflow redeploys that SHA with the existing schema. If a deployment times out after submission, inspect the Render deployment before dispatching again. A Git revert changes code history separately from the live schema.
4. If schema recovery is needed, rehearse Neon point-in-time restore on a separate branch within the available retention window, or restore a tested PostgreSQL export into another database. Verify sign-in, stock balances, and the movement history on that restored copy before switching any connection. Record the measured recovery time and any forward repair. [Neon branching and restore](https://neon.com/docs/introduction/branching)

For T09, use a disposable staging repository, its own hosted-demo environment, and a separate Render service and Neon database to exercise an unverified revision and a failed migration. For the live demo, record the verified release SHA, sign-in after an idle wake or restart, catalog persistence, and the rehearsal with the previous app against the newer schema.

## Free-tier limits

Render documents a 15-minute idle timeout, roughly a minute to wake, and 750 free instance hours per workspace per month. Its filesystem is ephemeral, so a restart or spin-down can require a fresh sign-in. Check workspace build and transfer quotas. Keep the service Free and omit a payment method if you want Render to suspend usage at the included limits instead of charging for overages. [Render Free limits](https://render.com/docs/free)

Neon Free includes 100 CU-hours, 1 GB of PostgreSQL storage, and 5 GB of public transfer per project, with compute scaling to zero after five idle minutes. The free instant restore window is six hours, subject to its retained-change limit. [Neon plan limits](https://neon.com/docs/introduction/plans#what-are-the-limits-and-quotas-for-the-free-plan)
