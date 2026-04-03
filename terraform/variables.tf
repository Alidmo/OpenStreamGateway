variable "subscription_id" {
  description = "Azure subscription ID"
  type        = string
}

variable "prefix" {
  description = "Resource name prefix (e.g. osg-prod, osg-staging)"
  type        = string
  default     = "osg-prod"
}

variable "location" {
  description = "Primary Azure region"
  type        = string
  default     = "westeurope"
}

variable "static_web_app_location" {
  description = "Azure Static Web Apps are only available in select regions"
  type        = string
  default     = "westeurope"
}

variable "gateway_api_key" {
  description = "API key for the X-Api-Key header (stored as Container App secret)"
  type        = string
  sensitive   = true
}

variable "tags" {
  description = "Tags applied to all resources"
  type        = map(string)
  default = {
    project     = "OpenStreamGateway"
    environment = "production"
    managed_by  = "terraform"
  }
}
