# Deployment Configuration Guide

This document lists all the variables and setup required to deploy Anime Feed Manager to Azure.

## GitHub Secrets (Required)

These must be configured as **Repository Secrets** in GitHub (Settings > Secrets and variables > Actions > Secrets).

### Azure Authentication (OIDC)

| Secret | Description |
|--------|-------------|
| `AZURE_CLIENT_ID` | Azure AD application (service principal) client ID |
| `AZURE_TENANT_ID` | Azure AD tenant ID |
| `AZURE_SUBSCRIPTION_ID` | Azure subscription ID |

For detailed OIDC setup instructions, see [OIDC-SETUP.md](OIDC-SETUP.md).

### Passwordless Authentication

| Secret | Description |
|--------|-------------|
| `PASSWORDLESS_API_SECRET` | Passwordless.dev API secret |

### Email (Resend SMTP)

| Secret | Description |
|--------|-------------|
| `SMTP_PASSWORD` | Resend API key: **Sending access**, restricted to the sender domain |

The sender domain must be verified in Resend (DKIM + return-path records). SMTP host, port (587, STARTTLS) and username default in `modules/functions.bicep`.

### Admin User Seeding

| Secret | Description |
|--------|-------------|
| `ADMIN_USER_ID` | Passwordless user ID for the admin user |
| `ADMIN_EMAIL` | Admin user email address |

## GitHub Variables

**Repository Variables** (Settings > Secrets and variables > Actions > Variables). Variables print unmasked in Actions logs, public on this repo: only values that are already public belong here.

| Variable | Required | Description |
|----------|----------|-------------|
| `PASSWORDLESS_API_KEY` | Yes | Passwordless.dev public API key (rendered into every page) |
| `SMTP_FROM_EMAIL` | Yes | Notification sender address on the Resend-verified domain |
| `CUSTOM_HOST_NAME` | No | See [Custom Domain](#custom-domain-optional) |

## Optional Parameters (Hardcoded Defaults)

These values are hardcoded in the infrastructure workflow (`.github/workflows/amf-infrastructure.yml`). Edit the workflow file to change them.

| Parameter | Default | Description |
|-----------|---------|-------------|
| `smtpFromName` | `Anime Feed Manager` | Email sender display name |
| `feedNotificationSchedule` | `0 0 * * * *` | Cron schedule for feed notifications (hourly) |
| `scrapingSchedule` | `0 0 4 * * 6` | Cron schedule for full library scraping (weekly Saturday 4 AM UTC) |
| `automatedBindingSchedule` | `0 20 5 * * *` | Cron schedule for automated SubsPlease bindings (daily 5:20 AM UTC) |
| `feedSettlementSchedule` | `0 40 6 * * *` | Cron schedule for nyaa feed settlement (daily 6:40 AM UTC) |

Binding and settlement run off the hour so they never start alongside the hourly nyaa run.

### Cron Schedule Format

Schedules use Azure Functions NCrontab format with **6 fields**:

```
┌───────────── second (0-59)
│ ┌───────────── minute (0-59)
│ │ ┌───────────── hour (0-23)
│ │ │ ┌───────────── day of month (1-31)
│ │ │ │ ┌───────────── month (1-12)
│ │ │ │ │ ┌───────────── day of week (0-6, Sunday=0)
│ │ │ │ │ │
* * * * * *
```

**Examples:**
- `0 0 * * * *` - Every hour at minute 0 (default for notifications)
- `0 0 0 * * *` - Every day at midnight UTC
- `0 0 4 * * 6` - Every Saturday at 4 AM UTC (default for scraping)
- `0 30 8 * * *` - Every day at 8:30 AM UTC
- `0 0 */6 * * *` - Every 6 hours

### Season Rush Mode

During anime season transitions (~1 day before to ~20 days after season start), enable "rush mode" to catch new series faster.

**Season start dates:** Winter (Jan 1), Spring (Apr 1), Summer (Jul 1), Fall (Oct 1)

#### Schedule Presets

| Mode | `scrapingSchedule` | Description |
|------|-------------------|-------------|
| **Normal** | `0 0 4 * * 6` | Weekly scraping |
| **Rush** | `0 0 4 * * *` | Daily scraping (4 AM UTC) |

#### CLI Commands

**Switch to Rush Mode:**

```bash
az functionapp config appsettings set \
  --name <FUNCTION_APP_NAME> \
  --resource-group <RESOURCE_GROUP> \
  --settings "ScrapingSchedule=0 0 4 * * *"
```

**Switch to Normal Mode:**

```bash
az functionapp config appsettings set \
  --name <FUNCTION_APP_NAME> \
  --resource-group <RESOURCE_GROUP> \
  --settings "ScrapingSchedule=0 0 4 * * 6"
```

**Check Current Settings:**

```bash
az functionapp config appsettings list \
  --name <FUNCTION_APP_NAME> \
  --resource-group <RESOURCE_GROUP> \
  --query "[?ends_with(name, 'Schedule')].{name:name, value:value}" \
  --output table
```

**Notes:**
- App settings changes trigger automatic Function App restart (~30 seconds)
- Schedule changes take effect immediately after restart

## Custom Domain (Optional)

Set the **Repository Variable** `CUSTOM_HOST_NAME` (Settings > Secrets and variables > Actions > Variables) to serve the web app on your own hostname, e.g. `app.example.com`. Unset, the app stays on its default `*.azurewebsites.net` hostname and none of the below is deployed.

### DNS records (create before setting the variable)

| Type | Name | Value | Notes |
|------|------|-------|-------|
| `CNAME` | `<subdomain>` | `<webAppName>.azurewebsites.net` | Must point directly at the app: no proxy (e.g. Cloudflare "DNS only"), no intermediate CNAME |
| `TXT` | `asuid.<subdomain>` | Web app domain verification ID | `az webapp show -g <RESOURCE_GROUP> -n <webAppName> --query customDomainVerificationId -o tsv` |

If the domain has `CAA` records, they must allow `digicert.com`.

### What the variable deploys

| Effect | Where |
|--------|-------|
| Hostname binding + free App Service Managed Certificate (auto-renewed), SNI TLS | `modules/blazor-app.bicep`, `modules/custom-host-sni.bicep` |
| `WebApp__CustomHostName` app setting: the web app answers 403 to any other host | `modules/blazor-app.bicep`, `Web/Hosting/CustomHost.cs` |
| Email links (`WebApp__BaseUrl`) and SignalR CORS use the custom hostname | `main.bicep` → `modules/functions.bicep` |

On the default hostname only `/health` and `/alive` answer (App Service health probes target it); everything else is 403.

### Passkeys

Passkeys are bound to the hostname they were registered on. After switching hosts, register a new passkey on the custom hostname and delete the old credential (Passwordless.dev `/credentials/delete`).

## Deployment Order

1. **Configure GitHub Secrets** - Add all required secrets listed above
2. **Run AMF Deploy with `infra` ticked** - Deploy Azure resources
   - This creates the storage account and other resources
   - **Note:** This run will fail at the "Seed Admin User" step because RBAC roles aren't set yet
3. **Grant RBAC to OIDC Principal** - Required for admin seeding and Functions deployment (see [OIDC-SETUP.md](OIDC-SETUP.md))
   - Storage Table Data Contributor (for admin seeding)
   - Storage Blob Data Contributor (for Functions deployment)
4. **Wait 5 minutes** - RBAC role propagation takes time
5. **Re-run AMF Deploy with `infra` ticked** - This time admin user seeding will succeed
6. **Deploy the apps** - Run AMF Deploy with `blazor` and `functions` ticked, or push app changes to `main`

## RBAC Setup for Deployer

The OIDC service principal (deployer) needs these Azure RBAC roles:

### Subscription/Resource Group Level (required before first deployment)

| Role | Purpose |
|------|---------|
| Contributor | Create and manage Azure resources |
| User Access Administrator | Assign RBAC roles to Function App and Web App managed identities |

### Storage Account Level (required after first deployment)

After the first infrastructure deployment creates the storage account, grant these additional roles:

#### Storage Table Data Contributor (for admin seeding)

```bash
az role assignment create \
  --assignee <AZURE_CLIENT_ID> \
  --role "Storage Table Data Contributor" \
  --scope /subscriptions/<SUBSCRIPTION_ID>/resourceGroups/<RESOURCE_GROUP>/providers/Microsoft.Storage/storageAccounts/<STORAGE_ACCOUNT>
```

#### Storage Blob Data Contributor (for Functions deployment)

The deployment uses Managed Identity (RBAC) instead of storage account keys. This means the deployer needs blob access to upload deployment packages:

```bash
az role assignment create \
  --assignee <AZURE_CLIENT_ID> \
  --role "Storage Blob Data Contributor" \
  --scope /subscriptions/<SUBSCRIPTION_ID>/resourceGroups/<RESOURCE_GROUP>/providers/Microsoft.Storage/storageAccounts/<STORAGE_ACCOUNT>
```

Wait 5 minutes for RBAC propagation before running the workflows.

## Resources Created

The Bicep templates create the following Azure resources:

| Resource | Description | SKU |
|----------|-------------|-----|
| Resource Group | Container for all resources | - |
| Storage Account | Tables, queues, and blobs | Standard_LRS |
| Function App Plan | Hosting plan for Functions | Flex Consumption (FC1) |
| Function App | Backend processing | - |
| Web App Plan | Hosting plan for Web App | Basic (B2) |
| Web App | Blazor SSR frontend | - |
| SignalR Service | Real-time notifications | Free_F1 |
| Application Insights | Telemetry from both hosts; workspace-based on an Azure-managed Log Analytics workspace | - |
| AFM Operations workbook | Dashboards over App Insights (see [Monitoring](#monitoring)) | - |
| Managed certificate + hostname binding | Only with `CUSTOM_HOST_NAME` (see [Custom Domain](#custom-domain-optional)) | Free |

**Notes:**
- The Web App Plan uses Basic B2 (2 cores, 3.5 GB RAM).
- Web App has health checks enabled at `/health` endpoint for Azure monitoring.
- Storage account has `allowBlobPublicAccess: true` to serve images publicly. The `images` container is set to `Blob` access (anonymous read, no listing).

### Manual: Enable Public Blob Access

If images aren't loading (409 Public access not permitted), run these commands:

```bash
# Step 1: Enable public access on storage account
az storage account update --name <STORAGE_ACCOUNT> --resource-group <RESOURCE_GROUP> --allow-blob-public-access true

# Step 2: Set images container to public blob access
az storage container set-permission --name images --account-name <STORAGE_ACCOUNT> --public-access blob --account-key $(az storage account keys list --account-name <STORAGE_ACCOUNT> --resource-group <RESOURCE_GROUP> --query "[0].value" -o tsv)
```

## Monitoring

Both apps export OpenTelemetry to Application Insights (`APPLICATIONINSIGHTS_CONNECTION_STRING`). Classic Application Insights is retired, so Azure attaches a managed Log Analytics workspace (`managed-<appInsightsName>-ws`, in its own resource group) to the component; the Bicep doesn't declare one.

The **AFM Operations** workbook (`workbooks/afm-operations.workbook.json`, deployed by `modules/common.bicep`) appears under the App Insights resource's Workbooks. Tabs: errors by feature, flows (notifications, library refresh, seasons and system events), providers (AnimeSchedule, scrape completeness, images), messaging (queue latency, send failures). Edit the JSON and push to `main`; the infrastructure workflow redeploys the same workbook. Ad-hoc queries: [docs/telemetry-queries.md](../docs/telemetry-queries.md).

## Workflows

`amf-deploy.yml` is the only entry point; the component workflows are reusable (`workflow_call`) and run only through it.

| Job | Runs when | Waits on |
|-----|-----------|----------|
| `changes` | Always; on push, `dorny/paths-filter` sets one flag per component | — |
| `tests` | `blazor` or `functions` flag set | `changes` |
| `infra` → `amf-infrastructure.yml` | `infra` flag set | `changes` |
| `blazor` → `amf-blazor.yml` | `blazor` flag set, and `infra`/`tests` succeeded or were skipped | `changes`, `infra`, `tests` |
| `functions` → `amf-functions.yml` | `functions` flag set, and `infra`/`tests` succeeded or were skipped | `changes`, `infra`, `tests` |

| Flag | Paths (Markdown excluded) |
|------|---------------------------|
| `infra` | `deployment/**`, `amf-infrastructure.yml` |
| `blazor` | Web, Web.BlazorComponents, Features, Shared, Services.Shared, `Directory.*.props`, `shared-variables.json`, `amf-blazor.yml` |
| `functions` | Functions, Web.BlazorComponents, Features, Shared, Services.Shared, `Directory.*.props`, `shared-variables.json`, `amf-functions.yml` |

- **Manual run**: Actions → AMF Deploy → Run workflow, tick the components; the ticks replace path detection.
- **Concurrency**: one `deploy-main` group, never cancelled. A pending run replaced by a newer one skips its changes — re-run manually with the affected components ticked.
- **Filters live in two places**: the job flags (`changes` step) and the `push.paths` union; keep them in step.

### Linting

[actionlint](https://github.com/rhysd/actionlint) (bundles shellcheck) checks expressions, `needs`, reusable-workflow secrets and inputs. From the repo root:

```bash
podman run --rm -v "$PWD:/repo:ro,Z" -w /repo docker.io/rhysd/actionlint:latest -no-color
```

Swap `podman` for `docker` if preferred. Exit code 0 means clean.

---

## Azure Functions Flex Consumption Plan

This deployment uses the **Flex Consumption** plan for Azure Functions.

### Why Flex Consumption?

| Feature | Linux Consumption (Legacy) | Flex Consumption |
|---------|---------------------------|------------------|
| **.NET 10 on Linux** | Not supported | Supported |
| **Cold starts** | Slower | Faster (Always Ready instances) |
| **Deployment** | WEBSITE_RUN_FROM_PACKAGE | One Deploy to blob container |
| **EOL** | September 30, 2028 | Current/recommended |

### Function App Managed Identity Roles

The Function App's system-assigned managed identity needs:
- Storage Blob Data Contributor (for deployments and blob access)
- Storage Queue Data Contributor (for queue triggers)
- Storage Table Data Contributor (for table storage)
- Storage Account Contributor (for deployment container access)

These are automatically assigned by the Bicep templates.

---

## Storage Authentication

Both apps reach storage through Managed Identity with service-URI settings; no storage keys are stored.

| App | Settings |
|---|---|
| Function App | `AzureWebJobsStorage__accountName`; `Aspire__Azure__Storage__Blobs__BlobConnection__ServiceUri` (and the Queues/Tables equivalents) for the storage clients; `QueueConnection__queueServiceUri` for queue triggers |
| Web App | `ConnectionStrings__BlobConnection`, `ConnectionStrings__QueueConnection`, `ConnectionStrings__TablesConnection` (service URIs) |

The Function App must not get `ConnectionStrings__QueueConnection`: queue triggers read it first and fail parsing a URI as a connection string.

The `azure/functions-action` detects RBAC mode when it sees `AzureWebJobsStorage__accountName` and uses the workflow's OIDC credentials to upload deployment packages.
