# Azure deployment preparation

Cloud deployments are disabled. The Bicep templates and workflow are ready for local validation and a future authorized deployment.

## Preview infrastructure

The subscription-scoped templates create a resource group per environment in East US 2 with one Linux B1 App Service plan, one web app, one Log Analytics workspace and one Application Insights component.

Install Azure CLI 2.76 or later and sign in to the intended subscription. Run the read-access preview using the explicit subscription ID.

```sh
bash scripts/azure-what-if.sh staging '<subscription-id>'
```

The script uses `ProviderNoRbac` validation. Review the detected changes before enabling any deployment. Bicep compilation has passed for dev, staging and prod. The live Azure what-if remains deferred until an authenticated subscription is available.

## Estimated monthly cost

Azure public retail pricing for East US 2 returned **$0.017/hour** for a Linux Basic B1 App Service plan on December 26, 2026.

| Resource | Estimate (USD) |
| --- | ---: |
| B1 hosting, one environment (730 hours) | $12.41/month |
| B1 hosting, all three environments | $37.23/month |
| Application Insights / Log Analytics | Usage-based ingestion and retention |
| Outbound network traffic | Usage-based |

These are illustrative retail hosting costs before discounts and taxes. Actual charges depend on usage, subscription pricing and regional availability. Review the [Azure pricing calculator](https://azure.microsoft.com/pricing/calculator/) and [Retail Prices API](https://learn.microsoft.com/rest/api/cost-management/retail-prices/azure-retail-prices). Stopping the web app leaves the allocated plan billable. Review and remove the dedicated resources when they are no longer required.

To refresh the hourly rate:

```sh
curl -fsSG 'https://prices.azure.com/api/retail/prices' \
  --data-urlencode "\$filter=armRegionName eq 'eastus2' and serviceName eq 'Azure App Service'" |
  jq '.Items[] | select(.productName == "Azure App Service Basic Plan - Linux" and .skuName == "B1" and .type == "Consumption") |
      {currencyCode, retailPrice, unitOfMeasure}'
```

## GitHub OIDC

Create GitHub environments named `dev`, `staging` and `prod`. Configure their deployment branch restrictions and environment-specific Azure identity variables:

- `AZURE_CLIENT_ID`
- `AZURE_TENANT_ID`
- `AZURE_SUBSCRIPTION_ID`

Use an environment-specific Microsoft Entra app or managed identity with a federated credential. For GitHub's environment-based subjects, configure the exact repository casing and environment:

| Field | Value |
| --- | --- |
| Issuer | `https://token.actions.githubusercontent.com` |
| Audience | `api://AzureADTokenExchange` |
| Subject | `repo:build-with-tayel/realtime-gRPC:environment:staging` |

Repeat with `dev` and `prod`. Each identity needs the control-plane permissions required to create the subscription-scoped resource group, deploy its resources, and publish the App Service package. Scope access to the dedicated deployment subscription and environment resources where possible. The workflow requests `id-token: write` for Azure Login. See [Azure OIDC authentication](https://learn.microsoft.com/azure/developer/github/connect-from-azure-openid-connect).

## Deployment workflow

The entry points are `deploy-dev.yml.disabled`, `deploy-staging.yml.disabled` and `deploy-prod.yml.disabled`. The reusable workflow also requires the repository variable `ENABLE_AZURE_DEPLOYMENT=true` and the corresponding branch.

When deployment is intentionally enabled, the workflow restores, builds, tests and publishes the API, signs in with OIDC, checks the .NET runtime catalog, previews infrastructure, provisions resources, builds the mobile bundles with the deployed API URL, deploys the API and verifies the two streaming protocols. Swagger UI is checked in dev and staging. Production checks that the UI returns 404.

Native gRPC uses the HTTPS public host on port 443 and the App Service gRPC proxy. Mobile gRPC-Web uses the same HTTPS URL as REST. No separate proxy deployment is necessary.

Cloud authentication, runtime availability, what-if, provisioning, telemetry ingestion and the deployed smoke tests remain pending. Deployment is currently disabled.
