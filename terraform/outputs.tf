output "gateway_url" {
  description = "FQDN of the Container App (public ingress)"
  value       = "https://${azurerm_container_app.gateway.ingress[0].fqdn}"
}

output "ui_url" {
  description = "URL of the Static Web App"
  value       = "https://${azurerm_static_web_app.ui.default_host_name}"
}

output "acr_login_server" {
  description = "Container Registry login server for CI/CD push"
  value       = azurerm_container_registry.osg.login_server
}

output "redis_hostname" {
  description = "Redis cache hostname"
  value       = azurerm_redis_cache.osg.hostname
}
