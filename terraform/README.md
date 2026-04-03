# Terraform — Azure Infrastructure

Provisions the full OpenStreamGateway production stack on Azure using the AzureRM provider ~> 4.0.

## Resources Provisioned

| Resource | SKU / Tier | Notes |
|---|---|---|
| Resource Group | — | All resources scoped here |
| Azure Container Registry | Basic | Image push/pull for Container App |
| **Azure Cache for Redis** | **Premium P1** | SignalR backplane. **IMPORTANT:** Premium or Standard (C1+) is required. The Basic/Free tier does NOT support Redis pub/sub (SUBSCRIBE/PUBLISH commands), which the SignalR backplane depends on. Using Basic will cause silent message delivery failures across replicas. |
| Log Analytics Workspace | PerGB2018 | Required by Container App Environment |
| Container App Environment | Consumption | Hosts the gateway Container App |
| Container App | 2–10 replicas | min_replicas=2 proves Redis backplane horizontal scaling |
| Static Web App | Free | Hosts the Vue 3 frontend |

## Prerequisites

- Terraform >= 1.9
- Azure CLI (`az login`)
- Docker (to push the API image to ACR)

## Quick Start

```bash
# 1. Authenticate
az login

# 2. Initialise providers
terraform init

# 3. Plan (review changes)
terraform plan -var="subscription_id=<YOUR_SUB_ID>" -var="gateway_api_key=<SECRET>"

# 4. Apply
terraform apply -var="subscription_id=<YOUR_SUB_ID>" -var="gateway_api_key=<SECRET>"
```

Or use a `terraform.tfvars` file:

```hcl
subscription_id = "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"
gateway_api_key = "your-production-api-key"
prefix          = "osg-prod"
location        = "westeurope"
```

## Push the API image

After `terraform apply`, push the Docker image to ACR:

```bash
# Login
az acr login --name $(terraform output -raw acr_login_server | cut -d. -f1)

# Build & push
docker build -t $(terraform output -raw acr_login_server)/openstream-gateway:latest .
docker push $(terraform output -raw acr_login_server)/openstream-gateway:latest
```

## Why Premium Redis?

The `Microsoft.AspNetCore.SignalR.StackExchangeRedis` backplane publishes every SignalR
group message to a Redis channel and all API replicas subscribe. Redis pub/sub is available
on **Standard (C1+) and Premium** tiers only.  Using the Basic tier will provision
successfully but the backplane will throw `ERR unknown command SUBSCRIBE` at runtime,
causing cross-instance event delivery to silently fail — exactly what our integration test
(`CrossInstanceDeliveryTests`) would catch.
