terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.0"
    }
  }
}

provider "azurerm" {
  features {}
  subscription_id = var.subscription_id
}

# ==============================================================================
# Resource Group
# ==============================================================================
resource "azurerm_resource_group" "osg" {
  name     = "${var.prefix}-rg"
  location = var.location
  tags     = var.tags
}

# ==============================================================================
# Azure Container Registry
# ==============================================================================
resource "azurerm_container_registry" "osg" {
  name                = "${replace(var.prefix, "-", "")}acr"
  resource_group_name = azurerm_resource_group.osg.name
  location            = azurerm_resource_group.osg.location
  sku                 = "Basic"
  admin_enabled       = true
  tags                = var.tags
}

# ==============================================================================
# Azure Cache for Redis — SignalR backplane
#
# NOTE: The SignalR Redis backplane uses Redis pub/sub (SUBSCRIBE / PUBLISH).
# Redis pub/sub is available on Standard (C1+) and Premium tiers only.
# The free/Basic tier does NOT support pub/sub and will cause the backplane
# to silently fail or throw connection errors.
# We provision Premium P1 here to support high-throughput pub/sub and
# to enable geo-replication for future disaster recovery.
# ==============================================================================
resource "azurerm_redis_cache" "osg" {
  name                = "${var.prefix}-redis"
  resource_group_name = azurerm_resource_group.osg.name
  location            = azurerm_resource_group.osg.location

  # Premium P1 = 6 GB, supports pub/sub (required for SignalR backplane),
  # clustering, and geo-replication. Standard C1 is the minimum viable tier.
  capacity = 1
  family   = "P"
  sku_name = "Premium"

  enable_non_ssl_port = false
  minimum_tls_version = "1.2"

  redis_configuration {
    maxmemory_policy = "noeviction" # backplane data must never be evicted
  }

  tags = var.tags
}

# ==============================================================================
# Log Analytics Workspace (required by Container App Environment)
# ==============================================================================
resource "azurerm_log_analytics_workspace" "osg" {
  name                = "${var.prefix}-law"
  resource_group_name = azurerm_resource_group.osg.name
  location            = azurerm_resource_group.osg.location
  sku                 = "PerGB2018"
  retention_in_days   = 30
  tags                = var.tags
}

# ==============================================================================
# Azure Container App Environment
# ==============================================================================
resource "azurerm_container_app_environment" "osg" {
  name                       = "${var.prefix}-cae"
  resource_group_name        = azurerm_resource_group.osg.name
  location                   = azurerm_resource_group.osg.location
  log_analytics_workspace_id = azurerm_log_analytics_workspace.osg.id
  tags                       = var.tags
}

# ==============================================================================
# Azure Container App — Gateway API (min 2 replicas for backplane proof)
# ==============================================================================
resource "azurerm_container_app" "gateway" {
  name                         = "${var.prefix}-app"
  resource_group_name          = azurerm_resource_group.osg.name
  container_app_environment_id = azurerm_container_app_environment.osg.id
  revision_mode                = "Single"
  tags                         = var.tags

  template {
    min_replicas = 2  # minimum 2 replicas proves Redis backplane horizontal scaling
    max_replicas = 10

    container {
      name   = "gateway"
      image  = "${azurerm_container_registry.osg.login_server}/openstream-gateway:latest"
      cpu    = 0.5
      memory = "1Gi"

      env {
        name  = "ASPNETCORE_ENVIRONMENT"
        value = "Production"
      }
      env {
        name  = "Gateway__RedisConnectionString"
        value = "${azurerm_redis_cache.osg.hostname}:${azurerm_redis_cache.osg.ssl_port},password=${azurerm_redis_cache.osg.primary_access_key},ssl=True,abortConnect=False"
      }
      env {
        name        = "Gateway__ApiKey"
        secret_name = "gateway-api-key"
      }
    }
  }

  secret {
    name  = "gateway-api-key"
    value = var.gateway_api_key
  }

  ingress {
    external_enabled = true
    target_port      = 8080

    traffic_weight {
      percentage      = 100
      latest_revision = true
    }
  }

  registry {
    server               = azurerm_container_registry.osg.login_server
    username             = azurerm_container_registry.osg.admin_username
    password_secret_name = "acr-password"
  }

  secret {
    name  = "acr-password"
    value = azurerm_container_registry.osg.admin_password
  }
}

# ==============================================================================
# Azure Static Web App — Vue 3 frontend
# ==============================================================================
resource "azurerm_static_web_app" "ui" {
  name                = "${var.prefix}-ui"
  resource_group_name = azurerm_resource_group.osg.name
  location            = var.static_web_app_location
  sku_tier            = "Free"
  sku_size            = "Free"
  tags                = var.tags
}
